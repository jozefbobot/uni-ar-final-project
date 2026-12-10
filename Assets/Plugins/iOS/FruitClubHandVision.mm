#import <ARKit/ARKit.h>
#import <UIKit/UIKit.h>
#import <Vision/Vision.h>
#import <os/lock.h>

#include <cmath>
#include <cstddef>
#include <cstdint>

extern "C" {

struct FruitClubHandPoint
{
    float x;
    float y;
    float confidence;
};

struct FruitClubHandSample
{
    double timestamp;
    int32_t hasHand;
    int32_t reserved;
    FruitClubHandPoint wrist;
    FruitClubHandPoint indexMcp;
    FruitClubHandPoint indexPip;
    FruitClubHandPoint indexDip;
    FruitClubHandPoint indexTip;
    FruitClubHandPoint middleMcp;
    FruitClubHandPoint ringMcp;
    FruitClubHandPoint littleMcp;
};

}

static_assert(sizeof(FruitClubHandPoint) == 12, "Unexpected hand point ABI");
static_assert(offsetof(FruitClubHandSample, wrist) == 16 && sizeof(FruitClubHandSample) == 112,
              "Unexpected hand sample ABI");

namespace {

// Mirrors UnityXRNativeSession_1 from the ARKit XR Plugin's UnityXRNativePtrs.h.
struct UnityNativeSessionV1
{
    int32_t version;
    void *session;
};

os_unfair_lock s_lock = OS_UNFAIR_LOCK_INIT;
int32_t s_generation;
uint64_t s_epoch;
bool s_initialized;
bool s_busy;
bool s_fresh;
double s_lastTimestamp = -1.0;
FruitClubHandSample s_latest;

dispatch_queue_t VisionQueue()
{
    static dispatch_queue_t queue;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        auto attributes = dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INITIATED, 0);
        queue = dispatch_queue_create("com.casinoar.fruitclub.hand-vision", attributes);
    });
    return queue;
}

UIInterfaceOrientation DisplayOrientation(int32_t orientation, CGSize viewport)
{
    if (orientation >= UIInterfaceOrientationPortrait && orientation <= UIInterfaceOrientationLandscapeRight)
        return static_cast<UIInterfaceOrientation>(orientation);

    // Submit runs on Unity's main thread. The window knows the actual orientation with rotation lock enabled.
    UIWindow *window = [UIApplication.sharedApplication.delegate window];
    UIInterfaceOrientation active = window.windowScene.interfaceOrientation;
    if (active != UIInterfaceOrientationUnknown)
        return active;

    return viewport.width > viewport.height ? UIInterfaceOrientationLandscapeRight : UIInterfaceOrientationPortrait;
}

CGImagePropertyOrientation VisionOrientation(CGAffineTransform display)
{
    // Ignore scaling and crop translation. The display's linear part tells Vision how to see the raw image upright.
    if (std::abs(display.b) > std::abs(display.a))
    {
        if (display.b >= 0)
            return display.c < 0 ? kCGImagePropertyOrientationRight : kCGImagePropertyOrientationLeftMirrored;
        return display.c >= 0 ? kCGImagePropertyOrientationLeft : kCGImagePropertyOrientationRightMirrored;
    }

    if (display.a >= 0)
        return display.d >= 0 ? kCGImagePropertyOrientationUp : kCGImagePropertyOrientationDownMirrored;
    return display.d >= 0 ? kCGImagePropertyOrientationUpMirrored : kCGImagePropertyOrientationDown;
}

CGPoint RawImagePoint(CGPoint point, CGImagePropertyOrientation orientation)
{
    // Vision returns normalized points in the oriented image with y up. ARKit's transform takes raw image y down.
    CGFloat x = point.x;
    CGFloat y = 1 - point.y;
    switch (orientation)
    {
        case kCGImagePropertyOrientationUp:            return CGPointMake(x, y);
        case kCGImagePropertyOrientationUpMirrored:    return CGPointMake(1 - x, y);
        case kCGImagePropertyOrientationDown:          return CGPointMake(1 - x, 1 - y);
        case kCGImagePropertyOrientationDownMirrored:  return CGPointMake(x, 1 - y);
        case kCGImagePropertyOrientationLeftMirrored:  return CGPointMake(y, x);
        case kCGImagePropertyOrientationRight:         return CGPointMake(y, 1 - x);
        case kCGImagePropertyOrientationRightMirrored: return CGPointMake(1 - y, 1 - x);
        case kCGImagePropertyOrientationLeft:          return CGPointMake(1 - y, x);
    }
    return CGPointMake(x, y);
}

FruitClubHandPoint ReadPoint(VNHumanHandPoseObservation *hand, VNHumanHandPoseObservationJointName name,
                             CGImagePropertyOrientation orientation, CGAffineTransform display) API_AVAILABLE(ios(14.0))
{
    VNRecognizedPoint *point = [hand recognizedPointForJointName:name error:nullptr];
    if (!point || point.confidence <= 0)
        return {};

    CGPoint screen = CGPointApplyAffineTransform(RawImagePoint(point.location, orientation), display);
    return {static_cast<float>(screen.x), static_cast<float>(1 - screen.y), point.confidence};
}

FruitClubHandSample Analyze(CVPixelBufferRef image, double timestamp, CGAffineTransform display) API_AVAILABLE(ios(14.0))
{
    // Accessed only from VisionQueue. A single reusable request and one retained camera buffer bound memory use.
    static VNDetectHumanHandPoseRequest *request;
    if (!request)
    {
        request = [[VNDetectHumanHandPoseRequest alloc] init];
        request.maximumHandCount = 1;
    }

    CGImagePropertyOrientation orientation = VisionOrientation(display);
    VNImageRequestHandler *handler = [[VNImageRequestHandler alloc] initWithCVPixelBuffer:image
                                                                              orientation:orientation options:@{}];
    FruitClubHandSample sample{};
    sample.timestamp = timestamp;
    if ([handler performRequests:@[ request ] error:nullptr])
    {
        VNHumanHandPoseObservation *hand = request.results.firstObject;
        if (hand)
        {
            sample.hasHand = 1;
            sample.wrist = ReadPoint(hand, VNHumanHandPoseObservationJointNameWrist, orientation, display);
            sample.indexMcp = ReadPoint(hand, VNHumanHandPoseObservationJointNameIndexMCP, orientation, display);
            sample.indexPip = ReadPoint(hand, VNHumanHandPoseObservationJointNameIndexPIP, orientation, display);
            sample.indexDip = ReadPoint(hand, VNHumanHandPoseObservationJointNameIndexDIP, orientation, display);
            sample.indexTip = ReadPoint(hand, VNHumanHandPoseObservationJointNameIndexTip, orientation, display);
            sample.middleMcp = ReadPoint(hand, VNHumanHandPoseObservationJointNameMiddleMCP, orientation, display);
            sample.ringMcp = ReadPoint(hand, VNHumanHandPoseObservationJointNameRingMCP, orientation, display);
            sample.littleMcp = ReadPoint(hand, VNHumanHandPoseObservationJointNameLittleMCP, orientation, display);
        }
    }

#if !__has_feature(objc_arc)
    [handler release];
#endif
    return sample;
}

bool CanSubmit(int32_t generation)
{
    os_unfair_lock_lock(&s_lock);
    if (!s_initialized)
    {
        s_generation = generation;
        s_initialized = true;
    }
    bool ready = !s_busy && s_generation == generation;
    os_unfair_lock_unlock(&s_lock);
    return ready;
}

bool ReserveFrame(int32_t generation, double timestamp, uint64_t &epoch)
{
    os_unfair_lock_lock(&s_lock);
    bool ready = !s_busy && s_generation == generation && timestamp > s_lastTimestamp;
    if (ready)
    {
        s_busy = true;
        s_lastTimestamp = timestamp;
        epoch = s_epoch;
    }
    os_unfair_lock_unlock(&s_lock);
    return ready;
}

void CompleteFrame(const FruitClubHandSample &sample, uint64_t epoch)
{
    os_unfair_lock_lock(&s_lock);
    if (s_epoch == epoch)
    {
        s_latest = sample;
        s_fresh = true;
    }
    s_busy = false;
    os_unfair_lock_unlock(&s_lock);
}

} // namespace

extern "C" __attribute__((visibility("default")))
void FruitClubHandVision_Reset(int32_t generation)
{
    os_unfair_lock_lock(&s_lock);
    s_generation = generation;
    s_initialized = true;
    ++s_epoch;
    s_lastTimestamp = -1.0;
    s_fresh = false;
    os_unfair_lock_unlock(&s_lock);
}

extern "C" __attribute__((visibility("default")))
void FruitClubHandVision_Submit(void *unityNativeSession, int32_t orientation, float viewportWidth,
                                float viewportHeight, int32_t generation)
{
    if (!unityNativeSession || !std::isfinite(viewportWidth) || !std::isfinite(viewportHeight) ||
        viewportWidth <= 0 || viewportHeight <= 0)
        return;

    if (@available(iOS 14.0, *))
    {
        if (!CanSubmit(generation))
            return;

        @autoreleasepool
        {
            auto nativeSession = static_cast<const UnityNativeSessionV1 *>(unityNativeSession);
            if (nativeSession->version != 1 || !nativeSession->session)
                return;

#if __has_feature(objc_arc)
            ARSession *session = (__bridge ARSession *)nativeSession->session;
#else
            ARSession *session = static_cast<ARSession *>(nativeSession->session);
#endif
            ARFrame *frame = session.currentFrame;
            CVPixelBufferRef image = frame.capturedImage;
            double timestamp = frame.timestamp;
            if (!image || !std::isfinite(timestamp))
                return;

            uint64_t epoch;
            if (!ReserveFrame(generation, timestamp, epoch))
                return;

            CGSize viewport = CGSizeMake(viewportWidth, viewportHeight);
            CGAffineTransform display = [frame displayTransformForOrientation:DisplayOrientation(orientation, viewport)
                                                                 viewportSize:viewport];
            CVPixelBufferRetain(image);
            dispatch_async(VisionQueue(), ^{
                FruitClubHandSample sample;
                @autoreleasepool
                {
                    sample = Analyze(image, timestamp, display);
                }
                CVPixelBufferRelease(image);
                CompleteFrame(sample, epoch);
            });
        }
    }
}

extern "C" __attribute__((visibility("default")))
int32_t FruitClubHandVision_Poll(int32_t generation, FruitClubHandSample *output)
{
    if (!output)
        return 0;

    os_unfair_lock_lock(&s_lock);
    bool ready = s_fresh && s_generation == generation;
    if (ready)
    {
        *output = s_latest;
        s_fresh = false;
    }
    os_unfair_lock_unlock(&s_lock);
    return ready ? 1 : 0;
}

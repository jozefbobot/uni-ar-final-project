# Casino AR

Casino AR je mobilná aplikácia vytvorená v Unity, ktorá umožňuje rozmiestniť šesť hier v rozšírenej realite (AR). Cez kameru telefónu si môžeš napríklad položiť ruletu na stôl, vedľa nej umiestniť automat a na stenu zavesiť terč na šípky.

**Všetky stávky a výhry sú vo virtuálnych kreditoch.** Dobíjanie kreditu iba simuluje platbu. Aplikácia nespracúva skutočné platby.

## Hry

| Názov v menu | Ako sa hrá |
| --- | --- |
| **Automat** | Vo Fruit Clube nastavíš stávku a roztočíš tri valce. Na iOS môžeš zapnúť aj ovládanie gestami ruky pred kamerou. |
| **Blackjack** | Hráš proti krupiérovi a snažíš sa priblížiť k súčtu 21 bez jeho prekročenia. Ak to karty dovoľujú, môžeš zdvojnásobiť stávku alebo rozdeliť pár. |
| **Ruleta** | Na európskej rulete s jednou nulou rozložíš žetóny na hraciu plochu a roztočíš koleso. |
| **Chrty** | Vyberieš si chrta, stavíš na jeho víťazstvo a sleduješ preteky na virtuálnej dráhe. |
| **Žumpizmus** | Na mriežke 5 × 4 miznú skupiny aspoň štyroch spojených rovnakých symbolov. Po doplnení polí môžu vzniknúť ďalšie výherné kombinácie. |
| **Šípky** | Hráš sám alebo proti botovi. Začínaš s 301 alebo 501 bodmi a posledným hodom musíš trafiť dvojnásobok tak, aby ti zostala presne nula. |

## Prvé spustenie na telefóne

1. Povoľ aplikácii prístup ku kamere.
2. Pomaly pohybuj telefónom, aby aplikácia rozpoznala povrchy v miestnosti.
3. V ponuke vyber hru a ťukni na rozpoznaný povrch. Pre **Šípky** vyber zvislú stenu, pre ostatné hry vodorovnú plochu, napríklad stôl alebo podlahu.
4. Rovnakým spôsobom môžeš pridať ďalšie hry. Z každej hry môže byť v miestnosti naraz iba jeden objekt.

Ak sa objekt nedá umiestniť, v nastaveniach zapni **Visualize Surfaces**. Uvidíš, ktoré plochy už aplikácia rozpoznala. Voľbou **Remove All Objects** odstrániš všetky umiestnené objekty.

### Virtuálna peňaženka

Na začiatku máš **500 kreditov**. Hry so stávkami používajú spoločný zostatok, ktorý sa ukladá lokálne cez Unity `PlayerPrefs` a zostáva zachovaný aj po zatvorení aplikácie. V peňaženke si môžeš dobiť 100, 500 alebo 1 000 kreditov, prípadne zadať vlastnú sumu.

## Spustenie projektu v Unity

Projekt používa **Unity 6000.3.10f1**, jazyk C#, AR Foundation 6.7.1 a XR Interaction Toolkit 3.5.1. Na rozpoznávanie prostredia využíva ARCore na Androide a ARKit na iOS.

| Platforma | Požiadavky podľa nastavení projektu | Potrebné nástroje |
| --- | --- | --- |
| Android | Android 10 (API 29) alebo novší a zariadenie s podporou ARCore | Android Build Support vrátane SDK, NDK a OpenJDK |
| iOS | iOS 15 alebo novší a zariadenie s podporou ARKit | macOS, iOS Build Support a Xcode |

1. Naklonuj repozitár.

   ```bash
   git clone https://github.com/jozefbobot/uni-ar-final-project.git
   ```

2. V Unity Hub nainštaluj uvedenú verziu editora s modulom pre cieľovú platformu.
3. V Unity Hub pridaj priečinok `uni-ar-final-project`, ktorý obsahuje `Assets`, `Packages` a `ProjectSettings`. Otvor projekt a počkaj na dokončenie importu balíkov.
4. V okne **Project** otvor scénu [SampleScene.unity](Assets/Scenes/SampleScene.unity).
5. V **File → Build Profiles** vyber cieľovú platformu a podľa potreby klikni na **Switch Platform**. Skontroluj, či je v zozname scén zahrnutá `Assets/Scenes/SampleScene.unity`.

### Android

Na telefóne povoľ ladenie cez USB, pripoj ho k počítaču a potvrď prístup na ladenie. V **Build Profiles** vyber zariadenie v poli **Run Device** a klikni na **Build And Run**.

### iOS

V **Build Profiles** klikni na **Build** a vyber priečinok pre projekt Xcode. V Xcode otvor vygenerovaný projekt, v nastaveniach cieľa **Unity-iPhone → Signing & Capabilities** vyber vývojársky tím a podľa potreby uprav **Bundle Identifier**. Ako cieľ vyber pripojený iPhone a spusti aplikáciu cez **Run**.

Ovládanie automatu Fruit Club gestami využíva Apple Vision a obraz z kamery ARKit. Táto funkcia je dostupná iba na fyzickom zariadení s iOS. V Unity Editore a na Androide sa automat ovláda dotykom alebo kliknutím.

## Štruktúra projektu

| Cesta | Obsah |
| --- | --- |
| [Assets/Scenes](Assets/Scenes) | Hlavná scéna s AR kamerou, ponukou hier a umiestňovaním objektov |
| [Assets/CasinoAR/Scripts](Assets/CasinoAR/Scripts) | Pravidlá hier, ovládanie, používateľské rozhranie a spoločná peňaženka |
| [Assets/CasinoAR/Prefabs](Assets/CasinoAR/Prefabs) | Pripravené herné objekty pre všetkých šesť hier |
| [Assets/CasinoAR/Editor](Assets/CasinoAR/Editor) | Nástroje na tvorbu herných objektov a úpravu zostavy pre iOS |
| [Assets/Plugins/iOS](Assets/Plugins/iOS) | Natívny doplnok na sledovanie ruky cez Apple Vision |
| [Packages/manifest.json](Packages/manifest.json) | Zoznam balíkov Unity a ich verzií |

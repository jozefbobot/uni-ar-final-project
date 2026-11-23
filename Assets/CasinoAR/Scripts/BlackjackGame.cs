using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CasinoAR
{
    /// <summary>
    /// Single-player blackjack rules and a virtual-credit wallet, independent of Unity and presentation.
    /// Stakes are reserved immediately; payouts include the returned stake. The dealer stands on soft 17.
    /// </summary>
    public sealed class BlackjackGame
    {
        public readonly struct Card
        {
            public int Rank { get; }
            public int Suit { get; }
            public string RankLabel => Rank == 1 ? "A" : Rank == 11 ? "J" : Rank == 12 ? "Q" : Rank == 13 ? "K" : Rank.ToString();
            public string SuitSymbol => Suit == 0 ? "♠" : Suit == 1 ? "♥" : Suit == 2 ? "♦" : "♣";
            public string Display => RankLabel + SuitSymbol;
            public bool IsRed => Suit == 1 || Suit == 2;

            internal Card(int rank, int suit)
            {
                Rank = rank;
                Suit = suit;
            }

            public override string ToString() => Display;
        }

        public sealed class Hand
        {
            readonly List<Card> m_Cards = new List<Card>();
            readonly ReadOnlyCollection<Card> m_CardsView;

            public IReadOnlyList<Card> Cards => m_CardsView;
            public int Bet { get; internal set; }
            public int Score => ScoreCards(m_Cards, out _);
            public bool IsSoft
            {
                get
                {
                    ScoreCards(m_Cards, out var soft);
                    return soft;
                }
            }
            public bool IsSplitHand { get; }
            public bool IsBlackjack => !IsSplitHand && m_Cards.Count == 2 && Score == 21;
            public bool IsFinished { get; internal set; }
            public string Result { get; internal set; } = string.Empty;

            internal Hand(int bet, bool isSplitHand = false)
            {
                Bet = bet;
                IsSplitHand = isSplitHand;
                m_CardsView = m_Cards.AsReadOnly();
            }

            internal void Add(Card card) => m_Cards.Add(card);
        }

        readonly CasinoWallet m_Wallet;
        readonly Random m_Random;
        readonly List<Card> m_Deck = new List<Card>(52);
        readonly List<Card> m_DealerCards = new List<Card>();
        readonly List<Hand> m_Hands = new List<Hand>(2);
        readonly ReadOnlyCollection<Card> m_DealerCardsView;
        readonly ReadOnlyCollection<Hand> m_HandsView;
        int m_NextCard;

        public int Credits => m_Wallet.Credits;
        public bool IsRoundActive { get; private set; }
        public bool RevealDealer { get; private set; }
        public IReadOnlyList<Card> DealerCards => m_DealerCardsView;
        public IReadOnlyList<Hand> Hands => m_HandsView;
        public int ActiveHandIndex { get; private set; } = -1;
        public int DealerScore => ScoreCards(m_DealerCards, out _);
        public bool DealerIsSoft
        {
            get
            {
                ScoreCards(m_DealerCards, out var soft);
                return soft;
            }
        }
        public string Message { get; private set; } = "Vyber stávku a rozdávaj.";

        Hand ActiveHand => IsRoundActive && ActiveHandIndex >= 0 && ActiveHandIndex < m_Hands.Count
            ? m_Hands[ActiveHandIndex]
            : null;

        public bool CanHit => ActiveHand != null && !ActiveHand.IsFinished;
        public bool CanStand => CanHit;
        public bool CanDouble => CanHit && !ActiveHand.IsSplitHand && ActiveHand.Cards.Count == 2 && Credits >= ActiveHand.Bet;
        // A split requires matching ranks. There is no re-splitting or doubling after a split.
        public bool CanSplit => CanHit && m_Hands.Count == 1 && ActiveHand.Cards.Count == 2 &&
            ActiveHand.Cards[0].Rank == ActiveHand.Cards[1].Rank && Credits >= ActiveHand.Bet;

        public BlackjackGame(int credits, Random random = null)
            : this(new CasinoWallet(credits), random)
        {
        }

        public BlackjackGame(CasinoWallet wallet, Random random = null)
        {
            m_Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            m_Random = random ?? new Random();
            m_DealerCardsView = m_DealerCards.AsReadOnly();
            m_HandsView = m_Hands.AsReadOnly();
        }

        public bool TryStart(int bet)
        {
            if (IsRoundActive)
                return Reject("Najprv dokonči aktuálne kolo.");
            if (bet != 10 && bet != 20 && bet != 50 && bet != 100 && bet != 200)
                return Reject("Vyber stávku 10, 20, 50, 100 alebo 200 kreditov.");
            if (!m_Wallet.TrySpend(bet))
                return Reject("Na túto stávku nemáš dosť kreditov.");

            ShuffleNewDeck();
            m_DealerCards.Clear();
            m_Hands.Clear();
            var hand = new Hand(bet);
            m_Hands.Add(hand);
            IsRoundActive = true;
            RevealDealer = false;
            ActiveHandIndex = 0;

            hand.Add(Draw());
            m_DealerCards.Add(Draw());
            hand.Add(Draw());
            m_DealerCards.Add(Draw());

            bool dealerBlackjack = DealerScore == 21;
            if (hand.IsBlackjack || dealerBlackjack)
            {
                hand.IsFinished = true;
                if (hand.IsBlackjack && dealerBlackjack)
                {
                    hand.Result = "Remíza";
                    ReturnCredits(bet);
                    Message = "Obaja máte blackjack. Stávka sa vracia.";
                }
                else if (hand.IsBlackjack)
                {
                    hand.Result = "Blackjack";
                    ReturnCredits(bet + bet * 3 / 2);
                    Message = "Blackjack! Výhra 3 : 2.";
                }
                else
                {
                    hand.Result = "Prehra";
                    Message = "Krupiér má blackjack.";
                }

                EndRound();
            }
            else
            {
                Message = "Tvoj ťah. Potiahni kartu alebo zostaň.";
            }

            return true;
        }

        public bool Hit()
        {
            if (!CanHit)
                return Reject("Teraz nemôžeš potiahnuť kartu.");

            var hand = ActiveHand;
            hand.Add(Draw());
            if (hand.Score >= 21)
            {
                hand.IsFinished = true;
                AdvanceHandOrResolve();
            }
            else
            {
                Message = m_Hands.Count == 1 ? "Tvoj ťah." : $"Hráš ruku {ActiveHandIndex + 1} z {m_Hands.Count}.";
            }

            return true;
        }

        public bool Stand()
        {
            if (!CanStand)
                return Reject("Teraz nemôžeš zostať.");

            ActiveHand.IsFinished = true;
            AdvanceHandOrResolve();
            return true;
        }

        public bool Double()
        {
            if (!CanDouble)
                return Reject("Zdvojnásobenie vyžaduje prvé dve karty, ďalšiu stávku a nerozdelenú ruku.");

            var hand = ActiveHand;
            if (!m_Wallet.TrySpend(hand.Bet))
                return Reject("Na zdvojnásobenie nemáš dosť kreditov.");
            hand.Bet *= 2;
            hand.Add(Draw());
            hand.IsFinished = true;
            AdvanceHandOrResolve();
            return true;
        }

        public bool Split()
        {
            if (!CanSplit)
                return Reject("Rozdelenie vyžaduje pár rovnakej hodnoty a kredity na druhú stávku; najviac dve ruky.");

            var original = ActiveHand;
            var firstCard = original.Cards[0];
            var secondCard = original.Cards[1];
            var first = new Hand(original.Bet, true);
            var second = new Hand(original.Bet, true);
            if (!m_Wallet.TrySpend(original.Bet))
                return Reject("Na rozdelenie nemáš dosť kreditov.");
            first.Add(firstCard);
            second.Add(secondCard);
            first.Add(Draw());
            second.Add(Draw());
            m_Hands[0] = first;
            m_Hands.Add(second);
            ActiveHandIndex = 0;

            bool splitAces = firstCard.Rank == 1;
            first.IsFinished = splitAces || first.Score == 21;
            second.IsFinished = splitAces || second.Score == 21;
            if (first.IsFinished)
                AdvanceHandOrResolve();
            else
                Message = "Hráš ruku 1 z 2. Po rozdelení sa stávka nezdvojnásobuje.";

            return true;
        }

        /// <summary>Adds virtual credits. The wallet is capped at Int32.MaxValue.</summary>
        public void AddCredits(int amount)
        {
            m_Wallet.AddCredits(amount);
        }

        void AdvanceHandOrResolve()
        {
            if (ActiveHand != null && ActiveHand.Score > 21)
                ActiveHand.Result = "Prehra";

            for (int i = ActiveHandIndex + 1; i < m_Hands.Count; i++)
            {
                if (m_Hands[i].IsFinished)
                    continue;

                ActiveHandIndex = i;
                Message = $"Hráš ruku {i + 1} z {m_Hands.Count}.";
                return;
            }

            ResolveDealer();
        }

        void ResolveDealer()
        {
            bool anySurvivingHand = false;
            foreach (var hand in m_Hands)
                anySurvivingHand |= hand.Score <= 21;

            if (anySurvivingHand)
            {
                while (DealerScore < 17)
                    m_DealerCards.Add(Draw());
            }

            int dealerScore = DealerScore;
            foreach (var hand in m_Hands)
            {
                hand.IsFinished = true;
                if (hand.Score > 21)
                {
                    hand.Result = "Prehra";
                }
                else if (dealerScore > 21 || hand.Score > dealerScore)
                {
                    hand.Result = "Výhra";
                    ReturnCredits(hand.Bet * 2);
                }
                else if (hand.Score == dealerScore)
                {
                    hand.Result = "Remíza";
                    ReturnCredits(hand.Bet);
                }
                else
                {
                    hand.Result = "Prehra";
                }
            }

            if (m_Hands.Count == 1)
            {
                Message = m_Hands[0].Score > 21
                    ? "Prehra. Prekročil si 21."
                    : $"{m_Hands[0].Result}. Krupiér má {dealerScore}.";
            }
            else
            {
                Message = $"Ruka 1: {m_Hands[0].Result}. Ruka 2: {m_Hands[1].Result}. Krupiér má {dealerScore}.";
            }

            EndRound();
        }

        void EndRound()
        {
            IsRoundActive = false;
            RevealDealer = true;
            ActiveHandIndex = -1;
        }

        void ReturnCredits(int amount)
        {
            m_Wallet.AddCredits(amount);
        }

        bool Reject(string message)
        {
            Message = message;
            return false;
        }

        void ShuffleNewDeck()
        {
            m_Deck.Clear();
            for (int suit = 0; suit < 4; suit++)
                for (int rank = 1; rank <= 13; rank++)
                    m_Deck.Add(new Card(rank, suit));

            for (int i = m_Deck.Count - 1; i > 0; i--)
            {
                int j = m_Random.Next(i + 1);
                var card = m_Deck[i];
                m_Deck[i] = m_Deck[j];
                m_Deck[j] = card;
            }

            m_NextCard = 0;
        }

        Card Draw()
        {
            if (m_NextCard >= m_Deck.Count)
                throw new InvalidOperationException("The blackjack deck is exhausted.");

            return m_Deck[m_NextCard++];
        }

        static int ScoreCards(IReadOnlyList<Card> cards, out bool soft)
        {
            int score = 0;
            int aces = 0;
            foreach (var card in cards)
            {
                if (card.Rank == 1)
                {
                    aces++;
                    score += 11;
                }
                else
                {
                    score += Math.Min(card.Rank, 10);
                }
            }

            int highAces = aces;
            while (score > 21 && highAces > 0)
            {
                score -= 10;
                highAces--;
            }

            soft = highAces > 0;
            return score;
        }
    }
}

using System;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Data;
using UnityEngine;

namespace FateRogue.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardSlots : MonoBehaviour
    {
        public sealed class PlayRequest
        {
            internal PlayRequest(int slot, CardDefinition card)
            {
                Slot = slot;
                Card = card;
            }

            public int Slot { get; }
            public CardDefinition Card { get; }
        }

        [SerializeField, Min(1)] private int capacity = 2;
        [SerializeField] private CardDefinition[] startingCards;

        private CardDefinition[] slots;
        private PlayRequest pendingPlay;
        private IDisposable pauseHandle;
        private bool transitioning;

        public event Action SlotsChanged;
        internal event Action CardSpent;

        public int Capacity => slots?.Length ?? Mathf.Max(1, capacity);

        private void Awake()
        {
            slots = new CardDefinition[Capacity];
            if (startingCards == null)
                return;

            foreach (CardDefinition card in startingCards)
                TryEquip(card);
        }

        public CardDefinition GetCard(int slot)
        {
            return HasSlot(slot) ? slots[slot] : null;
        }

        public bool TryEquip(CardDefinition card)
        {
            if (!card || slots == null || transitioning)
                return false;

            for (int slot = 0; slot < slots.Length; slot++)
            {
                if (slots[slot])
                    continue;

                slots[slot] = card;
                SlotsChanged?.Invoke();
                return true;
            }

            return false;
        }

        /// <summary>Starts a release. Pass null for worldPause when no pause service is installed.</summary>
        public bool TryBeginPlay(int slot, IWorldPause worldPause, out PlayRequest request)
        {
            request = null;
            if (transitioning || pendingPlay != null || !isActiveAndEnabled)
                return false;

            CardDefinition card = GetCard(slot);
            if (!card)
                return false;

            transitioning = true;
            var play = new PlayRequest(slot, card);
            pendingPlay = play;
            try
            {
                IDisposable acquired = worldPause?.AcquirePause();
                if (pendingPlay != play)
                {
                    acquired?.Dispose();
                    return false;
                }

                pauseHandle = acquired;
                request = play;
                return true;
            }
            catch
            {
                pendingPlay = null;
                throw;
            }
            finally
            {
                transitioning = false;
            }
        }

        public bool TryConfirmPlay(PlayRequest request, IDamageable target)
        {
            if (!IsPending(request))
                return false;

            transitioning = true;
            pendingPlay = null;
            bool consumed = false;
            try
            {
                if (target == null || (target is UnityEngine.Object targetObject && !targetObject))
                    return false;

                CardDefinition card = request.Card;
                if (!card)
                    return false;

                float damage = card.Damage;
                if (!float.IsFinite(damage) || damage <= 0f || !target.TryApplyDamage(damage))
                    return false;

                slots[request.Slot] = null;
                consumed = true;
                return true;
            }
            finally
            {
                try
                {
                    ReleasePause();
                }
                finally
                {
                    if (consumed)
                    {
                        CardSpent?.Invoke();
                        SlotsChanged?.Invoke();
                    }
                }
            }
        }

        public bool TryCancelPlay(PlayRequest request)
        {
            if (!IsPending(request))
                return false;

            transitioning = true;
            pendingPlay = null;
            ReleasePause();
            return true;
        }

        private void OnDisable()
        {
            // A pause provider can disable this component while acquiring the handle.
            if (transitioning)
                pendingPlay = null;
            else
                TryCancelPlay(pendingPlay);
        }

        private bool HasSlot(int slot)
        {
            return slots != null && slot >= 0 && slot < slots.Length;
        }

        private bool IsPending(PlayRequest request)
        {
            return !transitioning && request != null && request == pendingPlay;
        }

        private void ReleasePause()
        {
            IDisposable handle = pauseHandle;
            pauseHandle = null;
            try
            {
                handle?.Dispose();
            }
            finally
            {
                transitioning = false;
            }
        }
    }
}

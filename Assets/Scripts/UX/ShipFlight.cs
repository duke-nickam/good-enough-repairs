using System;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The flight times, in one place. Named fields with their default values, so
    /// the designer can change them on the ship view in the inspector. The defaults
    /// follow the GDD turnover: fly-out plus fly-in is about 5 seconds, and the
    /// day-start landing is about 2.5 seconds.
    /// </summary>
    [Serializable]
    public sealed class ShipFlightSettings
    {
        [Tooltip("Seconds a new ship takes to fly in from the flight's start onto its pad.")]
        public float flyInSeconds = 2.5f;

        [Tooltip("Seconds a released ship takes to fly from its pad to the flight's end.")]
        public float flyOutSeconds = 2.5f;
    }

    /// <summary>Where a bay's ship is in its flight.</summary>
    public enum FlightPhase
    {
        /// <summary>No ship in the bay.</summary>
        Empty,
        /// <summary>Flying in from the flight's start to the pad.</summary>
        FlyingIn,
        /// <summary>On the pad.</summary>
        Landed,
        /// <summary>Flying from the pad to the flight's end.</summary>
        FlyingOut
    }

    /// <summary>
    /// The flight of one bay's ship, as plain steps with a given delta time, so
    /// tests can run it without a scene. It knows no sprites and no camera.
    ///
    /// Position runs from 0 (the flight's start) through 1 (on the pad) to 2 (the
    /// flight's end); the view decides where those are. The ship's controls show only when Landed. While a ship
    /// flies out, a ship that arrives is held back (HasPending) and starts flying
    /// in only after the first one has left. The bay is locked while a ship flies.
    /// </summary>
    public sealed class ShipFlight
    {
        private readonly ShipFlightSettings settings;
        private float elapsed;

        public ShipFlight(ShipFlightSettings settings)
        {
            this.settings = settings ?? new ShipFlightSettings();
            Phase = FlightPhase.Empty;
        }

        /// <summary>The current phase.</summary>
        public FlightPhase Phase { get; private set; }

        /// <summary>True while a ship waits for the departing ship to leave.</summary>
        public bool HasPending { get; private set; }

        /// <summary>True while a ship flies in or out.</summary>
        public bool IsFlying
        {
            get { return Phase == FlightPhase.FlyingIn || Phase == FlightPhase.FlyingOut; }
        }

        /// <summary>True when drag, buy and release must be refused on this bay.</summary>
        public bool IsLocked
        {
            get { return IsFlying; }
        }

        /// <summary>True only after landing.</summary>
        public bool UiVisible
        {
            get { return Phase == FlightPhase.Landed; }
        }

        /// <summary>0 = the flight's start, 1 = on the pad, 2 = the flight's end.</summary>
        public float Position
        {
            get
            {
                float p = Progress;
                switch (Phase)
                {
                    case FlightPhase.FlyingIn: return 1f - (1f - p) * (1f - p);
                    case FlightPhase.FlyingOut: return 1f + p * p;
                    default: return 1f;
                }
            }
        }

        private float Progress
        {
            get
            {
                float duration = Phase == FlightPhase.FlyingIn ? settings.flyInSeconds : settings.flyOutSeconds;
                if (duration <= 0f) return 1f;
                return Mathf.Clamp01(elapsed / duration);
            }
        }

        /// <summary>
        /// A ship arrives. It starts flying in at once, unless a ship is flying out:
        /// then it waits for that one to leave.
        /// </summary>
        public void Arrive()
        {
            if (Phase == FlightPhase.FlyingOut)
            {
                HasPending = true;
                return;
            }
            Phase = FlightPhase.FlyingIn;
            elapsed = 0f;
        }

        /// <summary>The ship is released. It starts flying out. Does nothing for an empty bay.</summary>
        public void Depart()
        {
            if (Phase == FlightPhase.Empty) return;
            Phase = FlightPhase.FlyingOut;
            elapsed = 0f;
            HasPending = false;
        }

        /// <summary>Drops a ship that was waiting.</summary>
        public void CancelPending()
        {
            HasPending = false;
        }

        /// <summary>Back to an empty bay, with nothing waiting.</summary>
        public void Reset()
        {
            Phase = FlightPhase.Empty;
            elapsed = 0f;
            HasPending = false;
        }

        /// <summary>Moves the flight on by deltaTime seconds.</summary>
        public void Step(float deltaTime)
        {
            if (deltaTime < 0f) deltaTime = 0f;
            if (Phase == FlightPhase.FlyingIn)
            {
                elapsed += deltaTime;
                if (elapsed >= Mathf.Max(0f, settings.flyInSeconds))
                {
                    Phase = FlightPhase.Landed;
                    elapsed = 0f;
                }
            }
            else if (Phase == FlightPhase.FlyingOut)
            {
                elapsed += deltaTime;
                if (elapsed >= Mathf.Max(0f, settings.flyOutSeconds))
                {
                    elapsed = 0f;
                    if (HasPending)
                    {
                        HasPending = false;
                        Phase = FlightPhase.FlyingIn;
                    }
                    else
                    {
                        Phase = FlightPhase.Empty;
                    }
                }
            }
        }
    }
}

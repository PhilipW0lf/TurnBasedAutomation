using System;
using HexMap.UnityScripts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Automation.Classes
{
    public class TimeController : MonoBehaviour
    {
        public enum TimeState
        {
            Running,
            Paused,
            RoundEnded
        }

        [Header("References")]
        public HexGrid planet;
        public event Action RoundEnded;
        public event Action RoundStarted;
        public static event Action<float> OnGameMinutesPassed;
        public static event Action OnTurn;

        [Header("Time Setup")]
        public float visualTimeOffset;
        public float dayLengthInMinutes = 1f;

        [Range(0f, 24f)]
        public float roundEndHour = 7f;

        [Header("Runtime Controls")]
        [SerializeField] private TimeState _state = TimeState.Running;
        [SerializeField] private float _speedMultiplier = 1f;

        [Header("Status (Read Only)")]
        [SerializeField] private float _timeOfDay; // 0..1
        private float _secondsCounter;

        private bool _endTriggeredThisRound;

        public float TimeOfDay => _timeOfDay;
        public TimeState State => _state;
        public float SpeedMultiplier => _speedMultiplier;

        private void Update()
        {
            if (planet == null) return;

            float totalSecondsPerDay = Mathf.Max(1f, dayLengthInMinutes * 60f);
            float daySpeed01PerSecond = 1f / totalSecondsPerDay;

            if (_state == TimeState.Running)
            {
                planet.SetOrbitSpeedMultiplier(_speedMultiplier);

                float dt = Time.deltaTime * _speedMultiplier;
                float prevTime = _timeOfDay;

                _timeOfDay = Mathf.Repeat(_timeOfDay + daySpeed01PerSecond * dt, 1f);
                planet.SetTimeOfDay(_timeOfDay);

                // Calculate elapsed game minutes
                // A full day is 1440 game minutes (24 hours * 60 minutes).
                // totalSecondsPerDay is how many REAL seconds it takes for a full day.
                // ratio = 1440 / totalSecondsPerDay (game minutes per real second)
                float ratio = 1440f / totalSecondsPerDay;
                float elapsedGameMinutes = dt * ratio; 
                OnGameMinutesPassed?.Invoke(elapsedGameMinutes);

                float endTime01 = GetInternalTimeForVisualHour(roundEndHour);

                if (!_endTriggeredThisRound && CrossedTime(prevTime, _timeOfDay, endTime01))
                {
                    _endTriggeredThisRound = true;
                    EndRound();
                    return;
                }

                _secondsCounter += dt;
                if (_secondsCounter >= 1f)
                {
                    OnSecondPassed();
                    _secondsCounter -= 1f;
                }
            }
            else
            {
                planet.SetOrbitSpeedMultiplier(0f);
                planet.SetTimeOfDay(_timeOfDay);
            }
        }

        private static bool CrossedTime(float prev01, float curr01, float target01)
        {
            if (prev01 <= curr01)
                return target01 > prev01 && target01 <= curr01;

            return target01 > prev01 || target01 <= curr01;
        }

        private float GetInternalTimeForVisualHour(float hour)
        {
            float visual01 = Mathf.Repeat(hour / 24f, 1f);
            return Mathf.Repeat(visual01 - visualTimeOffset, 1f);
        }

        public void StartNextRound()
        {
            _state = TimeState.Running;
            _speedMultiplier = 1f;
            _secondsCounter = 0f;
            _endTriggeredThisRound = false;

            RoundStarted?.Invoke();
        }

        private void OnSecondPassed()
        {
            float visualTime = (_timeOfDay + visualTimeOffset) % 1f;
            int hours = Mathf.FloorToInt(visualTime * 24);
            int minutes = Mathf.FloorToInt((visualTime * 24 * 60) % 60);

            Debug.Log($"Planet Heartbeat - Current Time: {hours:00}:{minutes:00}, {_timeOfDay}");
        }

        public void Pause()
        {
            if (_state == TimeState.RoundEnded) return;
            _state = TimeState.Paused;

            if (planet != null)
                planet.SetOrbitSpeedMultiplier(0f);
        }

        public void Continue()
        {
            if (_state == TimeState.RoundEnded) return;
            _state = TimeState.Running;
            _speedMultiplier = 1f;

            if (planet != null)
                planet.SetOrbitSpeedMultiplier(_speedMultiplier);
        }

        private void EndRound()
        {
            _state = TimeState.RoundEnded;
            _speedMultiplier = 1f;
            _secondsCounter = 0f;

            _timeOfDay = GetInternalTimeForVisualHour(roundEndHour);
            _timeOfDay = Mathf.Repeat(_timeOfDay, 1f);

            if (planet != null)
            {
                planet.SetOrbitSpeedMultiplier(0f);
                planet.SetTimeOfDay(_timeOfDay);
            }

            OnSecondPassed();
            RoundEnded?.Invoke();
        }

        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = Mathf.Clamp(multiplier, 0.1f, 10f);
        }
    }
}
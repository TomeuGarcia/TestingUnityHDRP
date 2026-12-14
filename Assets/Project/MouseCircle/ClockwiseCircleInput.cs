using UnityEngine;



namespace MouseCircle
{

    public class ClockwiseCircleInput
    {
        [System.Serializable]
        public class Modifiers
        {
            [SerializeField, Min(0.0f)] public float weight_Angle = 1.0f;
            [SerializeField, Min(0.0f)] public float weight_Magnitude = 1.0f;
            [Space(5)]
            // NEW: movement magnitude at which the angular contribution reaches
            // full strength. Below this value, angular contribution is scaled down.
            // This controls small-circle sensitivity without changing either weight.
            [Tooltip("Reference movement magnitude at which the angular contribution reaches full strength. Lower values make small circles less effective.")]
            [SerializeField, Min(0.001f)] public float angleMagnitudeReference = 0.5f;
            [Space(5)]
            [SerializeField, Min(0.0f)] public float resultMultiplier = 10.0f;
        }

        private struct AccumulatedState
        {
            public Vector2 positionDelta;
            public Vector2 positionDelta_Direction;
            public float positionDelta_Magnitude;
            public float deltaTime;      
            public float resultingAngle;      
            public void Reset()
            {
                positionDelta = Vector2.zero;
                positionDelta_Direction = Vector2.zero;
                positionDelta_Magnitude = 0.0f;
                deltaTime = 0.0f;
                resultingAngle = 0.0f;
            }
            public void Copy(AccumulatedState other)
            {
                positionDelta = other.positionDelta;
                positionDelta_Direction = other.positionDelta_Direction;
                positionDelta_Magnitude = other.positionDelta_Magnitude;
                deltaTime = other.deltaTime;
                resultingAngle = other.resultingAngle;
            }
            public void BakePositionDelta()
            {
                float magnitude = positionDelta.magnitude;
                if (magnitude < 0.0001f)
                {
                    positionDelta_Magnitude = 0.0f;
                    positionDelta_Direction = Vector2.zero;
                }
                else
                {
                    positionDelta_Magnitude = magnitude;
                    positionDelta_Direction = positionDelta / magnitude;
                }
            }
        }

        private bool _needsToReset;
        private bool _previousLoopWasIncorrect;
        private float _oldTotalAngle;
        private float _previousNewTotalAngle;

        private AccumulatedState _accumulatedState_Previous;
        private AccumulatedState _accumulatedState_Current;

        public void Initialize()
        {
            _needsToReset = true;
            _previousLoopWasIncorrect = false;
            _oldTotalAngle = 0.0f;
            _previousNewTotalAngle = 0.0f;
            _accumulatedState_Previous.Reset();
            _accumulatedState_Current.Reset();
        }

        public void OnStopCheckingInput()
        {
            _needsToReset = true;
            _accumulatedState_Previous.Reset();
            _accumulatedState_Current.Reset();
        }

        public bool ProcessInputIntoClockwiseAngle(Modifiers modifiers, float deltaTime, Vector2 rawInput_PositionDelta, out float resultingAngle)
        {
            // The input is processed in batches with a 30 FPS reference interval.
            const float MinDeltaTime = 1.0f / 30;       // original hardcoded interval
            _accumulatedState_Current.deltaTime += deltaTime;

            // CHANGED: normalize accumulated per-frame displacement against the
            // 30 FPS reference. At frame times above 1/30 s, use the actual elapsed
            // time; at faster frame rates, use the fixed reference interval.
            // This preserves the intended reference scale used by the rest of the
            // algorithm; validate sub-30 FPS behaviour separately if needed.
            float inputTimeScale = Mathf.Max(deltaTime, MinDeltaTime);
            _accumulatedState_Current.positionDelta +=
                rawInput_PositionDelta * inputTimeScale;

            bool shouldReturnPreviousState =
                _accumulatedState_Current.deltaTime < MinDeltaTime;

            if (shouldReturnPreviousState)
            {
                if (_accumulatedState_Previous.deltaTime < 0.0001f)
                {
                    resultingAngle = 0.0f;
                    return false;
                }

                // CHANGED: reuse the previous batch's 30 FPS-normalized target as-is.
                // Do not multiply it by this individual frame's deltaTime; doing so
                // made the target fluctuate within the same input-processing window.
                resultingAngle = _accumulatedState_Previous.resultingAngle;
                return true;
            }
            _accumulatedState_Current.BakePositionDelta();

            if (_accumulatedState_Current.positionDelta_Magnitude < 0.0001f)
            {
                resultingAngle = 0.0f;
                _accumulatedState_Current.resultingAngle = resultingAngle;
                _accumulatedState_Previous.Copy(_accumulatedState_Current);
                _accumulatedState_Current.Reset();
                return false;
            }

            resultingAngle = 0.0f;


            ///// Do this because of small framerates
            const float MaxMagnitudeStep = 10.0f;       // hardcoded constant
            const float MagnitudeToBendAngle = 0.08f;   // hardcoded constant

            float positionDelta_Magnitude = _accumulatedState_Current.positionDelta_Magnitude;
            Vector2 positionDelta_Direction = _accumulatedState_Current.positionDelta_Direction;

            int steps = (int)Mathf.Ceil(positionDelta_Magnitude / MaxMagnitudeStep);
            if (steps > 1 && steps % 2 == 1) { steps += 1; }
            float magnitudeStep = positionDelta_Magnitude / steps;
            float stepBendAngle = (steps == 1 ? 0.0f : positionDelta_Magnitude * MagnitudeToBendAngle) * Mathf.Deg2Rad;
            int halfSteps = steps / 2;
            for (int i = 0; i < steps; ++i)
            {
                float bendAngle = (stepBendAngle * halfSteps) - (stepBendAngle * (i + 0.5f));
                Vector2 positionDelta_StepDirection = Rotate(positionDelta_Direction, bendAngle).normalized;
                //Debug.Log($"{i}/{steps}      {positionDelta_StepDirection}    {positionDelta_Direction}");
                bool correctLoop = ProcessInputIntoClockwiseAngle_Iteration(modifiers, positionDelta_StepDirection, magnitudeStep, out float resultingAngleIteration);
                if (correctLoop)
                {
                    resultingAngle += resultingAngleIteration;
                }
                else
                {
                    resultingAngle = 0.0f;
                    break;
                }
            }
            /////

            // Keep the original correction for batches that exceed the 1/30 s
            // reference interval. This limits the accumulated result for long frames.
            float framerateCorrection = Mathf.Min(1.0f, MinDeltaTime / _accumulatedState_Current.deltaTime);
            resultingAngle *= framerateCorrection;

            resultingAngle *= modifiers.resultMultiplier;
            _accumulatedState_Current.resultingAngle = resultingAngle;
            _accumulatedState_Previous.Copy(_accumulatedState_Current);
            _accumulatedState_Current.Reset();
            //Debug.Log(resultingAngle);
            return true;
        }

        private bool ProcessInputIntoClockwiseAngle_Iteration(Modifiers modifiers, Vector2 positionDelta_Direction, float positionDelta_Magnitude, out float resultingAngle)
        {
            float angle_DirectionY = Atan2Deg(positionDelta_Direction.y, positionDelta_Direction.x);

            // Raw values of   angle_DirectionY = (-0, -180) and (+180, +0)
            float newTotalAngle = angle_DirectionY < 0.0f
                ? Mathf.Abs(angle_DirectionY)
                : 360.0f - angle_DirectionY;

            if (_needsToReset)
            {
                _needsToReset = false;
                _previousLoopWasIncorrect = false;
                _oldTotalAngle = newTotalAngle;
                _previousNewTotalAngle = newTotalAngle;
            }


            bool looped_180 = _previousNewTotalAngle < 180.0f && newTotalAngle > 179.999f;
            bool looped_360 = (_previousNewTotalAngle > newTotalAngle) && (newTotalAngle < (_previousNewTotalAngle - 180.0f));

            float angleDifference = Mathf.DeltaAngle(_oldTotalAngle, newTotalAngle);
            float angleDifferenceManual = newTotalAngle - _oldTotalAngle;
            bool loopedIncorrectly = _previousLoopWasIncorrect && looped_180;
            bool loopIsIncorrect = (angleDifference < 0.001f || angleDifferenceManual < 0.001f || loopedIncorrectly) /*&& !looped_360*/;
            if (loopIsIncorrect)
            {
                if (looped_360 || (!_previousLoopWasIncorrect && angleDifference >= 0.0f))
                {
                    loopIsIncorrect = false;
                }
            }
            

            if (false)
            {
                SetDebugText($"" +
                    $"og {NumToString(angle_DirectionY)}   " +
                    $"old {NumToString(_oldTotalAngle)}   new {NumToString(newTotalAngle)}   " +
                    $"dif {NumToString(angleDifference)}   dim {NumToString(angleDifferenceManual)}     " +
                    $"girOk={!loopIsIncorrect}      loopedPrevGirIncorrecte={loopedIncorrectly}");
            }


            float finalAngle = 0.0f;
            if (loopIsIncorrect)
            {
                finalAngle = 0.0f;
                angleDifference = 0.0f;
                //Debug.Log("IT 1");
            }
            else
            {
                // NEW: small circles can still produce large direction-angle changes.
                // Scale only the angular term according to movement magnitude; the
                // magnitude term and the existing weight_Magnitude are unchanged.
                // At/above angleMagnitudeReference the angular term has full strength.
                float angleMagnitudeFactor = Mathf.Clamp01(positionDelta_Magnitude / modifiers.angleMagnitudeReference);

                // Original angleDifference * weight_Angle, now attenuated for small moves.
                float angularContribution =
                    angleDifference * modifiers.weight_Angle * angleMagnitudeFactor;

                // Original magnitude contribution is deliberately preserved.
                float magnitudeContribution =
                    positionDelta_Magnitude * modifiers.weight_Magnitude;

                finalAngle = angularContribution + magnitudeContribution;

                if (false)
                {
                    Debug.Log($"a {angleDifference}       m {positionDelta_Magnitude}       com={finalAngle}");
                }
            }


            _previousNewTotalAngle = newTotalAngle;
            _oldTotalAngle = (_oldTotalAngle + angleDifference) % 360.0f;
            _previousLoopWasIncorrect = loopIsIncorrect;

            if (loopIsIncorrect)
            {
                if (loopedIncorrectly)
                {
                    _oldTotalAngle = newTotalAngle;
                    //Debug.Log("IT 2");
                }
                resultingAngle = 0.0f;
                //Debug.Log("IT 3");
                return false;
            }

            resultingAngle = finalAngle;
            //Debug.Log("IT 4");
            return true;
        }






        private void SetDebugText(string text)
        {
            //_debugText.text = text;
            Debug.Log(text);
        }

        private float Atan2Deg(float y, float x)
        {
            return Mathf.Atan2(y, x) * Mathf.Rad2Deg;
        }

        private string NumToString(float n)
        {
            string s = n.ToString("000.000");
            if (n >= 0.0f) s = '+' + s;
            return s;
        }

        public static Vector2 Rotate(Vector2 vector, float deltaRadians)
        {
            return new Vector2(
                vector.x * Mathf.Cos(deltaRadians) - vector.y * Mathf.Sin(deltaRadians),
                vector.x * Mathf.Sin(deltaRadians) + vector.y * Mathf.Cos(deltaRadians)
            );
        }

    }



}
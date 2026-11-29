using UnityEngine;



namespace MouseCircle
{

    public class ClockwiseCircleInput
    {
        [System.Serializable]
        public class Configuration
        {
            [SerializeField, Min(0.0f)] public float weight_Angle = 1.0f;
            [SerializeField, Min(0.0f)] public float weight_Magnitude = 1.0f;
            [Space(5)]
            [SerializeField, Min(0.0f)] public float resultMultiplier = 10.0f;
        }

        private Configuration _configuration;
        private bool _needsToReset;
        private bool _previousLoopWasIncorrect;
        private float _oldTotalAngle;
        private float _previousNewTotalAngle;
        private float _previousValidNewTotalAngle;

        public void Initialize(Configuration configuration)
        {
            _configuration = configuration;
            _needsToReset = true;
            _previousLoopWasIncorrect = false;
            _oldTotalAngle = 0.0f;
            _previousNewTotalAngle = 0.0f;
            _previousValidNewTotalAngle = 0.0f;
        }

        public void OnStopCheckingInput()
        {
            _needsToReset = true;
        }

        public bool ProcessInputIntoClockwiseAngle(float deltaTime, Vector2 rawInput_PositionDelta, out float resultingAngle)
        {
            float rawInput_PositionDeltaMagnitude = rawInput_PositionDelta.magnitude;
            if (rawInput_PositionDeltaMagnitude < 0.0001f)
            {
                resultingAngle = 0.0f;
                return false;
            }

            resultingAngle = 0.0f;
            Vector2 positionDelta_Direction = rawInput_PositionDelta / rawInput_PositionDeltaMagnitude;
            float positionDelta_Magnitude = rawInput_PositionDeltaMagnitude;

            ///// Do this because of small framerates
            const float MaxMagnitudeStep = 10.0f;       // hardcoded constant
            const float MagnitudeToBendAngle = 0.08f;   // hardcoded constant

            int steps = (int)Mathf.Ceil(rawInput_PositionDeltaMagnitude / MaxMagnitudeStep);
            if (steps > 1 && steps % 2 == 1) { steps += 1; }
            float magnitudeStep = rawInput_PositionDeltaMagnitude / steps;
            float stepBendAngle = (steps == 1 ? 0.0f : rawInput_PositionDeltaMagnitude * MagnitudeToBendAngle) * Mathf.Deg2Rad;
            int halfSteps = steps / 2;
            for (int i = 0; i < steps; ++i)
            {
                float bendAngle = (stepBendAngle * halfSteps) - (stepBendAngle * (i + 0.5f));
                Vector2 positionDelta_StepDirection = Rotate(positionDelta_Direction, bendAngle).normalized;
                //Debug.Log($"{i}/{steps}      {positionDelta_StepDirection}    {positionDelta_Direction}");
                ProcessInputIntoClockwiseAngle_Iteration(positionDelta_StepDirection, magnitudeStep, out float resultingAngleIteration);
                resultingAngle += resultingAngleIteration;
            }
            /////

            resultingAngle = resultingAngle * deltaTime * _configuration.resultMultiplier;
            return true;
        }

        private bool ProcessInputIntoClockwiseAngle_Iteration(Vector2 positionDelta_Direction, float positionDelta_Magnitude, out float resultingAngle)
        {
            float angle_DirectionY = Atan2Deg(positionDelta_Direction.y, positionDelta_Direction.x);
            float angle_DirectionX = Atan2Deg(positionDelta_Direction.x, positionDelta_Direction.y);
            float angle_DirectionYn = Atan2Deg(positionDelta_Direction.y, -positionDelta_Direction.x);
            float angle_DirectionXn = Atan2Deg(positionDelta_Direction.x, -positionDelta_Direction.y);

            float angle_DirectionY_OG = angle_DirectionY;
            if (angle_DirectionY < 0.0f) angle_DirectionY = -angle_DirectionY;
            if (angle_DirectionX < 0.0f) angle_DirectionX = -angle_DirectionX;
            if (angle_DirectionYn < 0.0f) angle_DirectionYn = -angle_DirectionYn;
            if (angle_DirectionXn < 0.0f) angle_DirectionXn = -angle_DirectionXn;

            float angle_FromDirection = Mathf.Max(angle_DirectionY, angle_DirectionX, angle_DirectionYn, angle_DirectionXn);

            // Raw values of   angle_DirectionY_OG = (-0, -180) and (+180, +0)
            float newTotalAngle = angle_DirectionY_OG < 0.0f
                ? Mathf.Abs(angle_DirectionY_OG)
                : 360.0f - angle_DirectionY_OG;

            if (_needsToReset)
            {
                _needsToReset = false;
                _previousLoopWasIncorrect = false;
                _oldTotalAngle = newTotalAngle;
                _previousNewTotalAngle = newTotalAngle;
                _previousValidNewTotalAngle = newTotalAngle;
            }



            bool looped = _previousNewTotalAngle < 180.0f && newTotalAngle > 179.999f;

            float prevAndNewSum = newTotalAngle + _previousValidNewTotalAngle;
            const float LoopThreshold = 10.0f;  // Hardcoded value, but i don't know a better way to cheeck the loops :(
            bool loopedPast360 = _oldTotalAngle > (360.0f - LoopThreshold) && newTotalAngle < LoopThreshold;


            float angleDifference = Mathf.DeltaAngle(_oldTotalAngle, newTotalAngle);
            float angleDifferenceManual = newTotalAngle - _oldTotalAngle;
            bool loopedPrevGirIncorrecte = _previousLoopWasIncorrect && looped;
            bool loopIsIncorrect = angleDifference < 0.001f || angleDifferenceManual < 0.001f || loopedPrevGirIncorrecte;
            if (loopedPast360 && !_previousLoopWasIncorrect && angleDifference > 0.0f)
            {
                loopIsIncorrect = false;
            }


            if (false)
            {
                SetDebugText($"" +
                    $"og {NumToString(angle_DirectionY_OG)}   " +
                    $"old {NumToString(_oldTotalAngle)}   new {NumToString(newTotalAngle)}   " +
                    $"dif {NumToString(angleDifference)}   dim {NumToString(angleDifferenceManual)}     " +
                    $"dir {NumToString(angle_FromDirection)}      " +
                    $"girOk={!loopIsIncorrect}      loopedPrevGirIncorrecte={loopedPrevGirIncorrecte}");
            }


            float finalAngle = 0.0f;
            if (loopIsIncorrect)
            {
                finalAngle = 0.0f;
                angleDifference = 0.0f;
            }
            else
            {
                float angleAndMagnitudeCombined = (_configuration.weight_Angle / angleDifference) + (positionDelta_Magnitude * _configuration.weight_Magnitude);
                finalAngle = angleAndMagnitudeCombined;

                if (false)
                {
                    Debug.Log($"a {angleDifference}       m {positionDelta_Magnitude}       com={angleAndMagnitudeCombined}");
                }
            }


            _previousNewTotalAngle = newTotalAngle;
            _oldTotalAngle = (_oldTotalAngle + angleDifference) % 360.0f;
            _previousLoopWasIncorrect = loopIsIncorrect;

            if (loopIsIncorrect)
            {
                if (loopedPrevGirIncorrecte)
                {
                    _oldTotalAngle = newTotalAngle;
                }
                resultingAngle = 0.0f;
                return true;
            }

            _previousValidNewTotalAngle = newTotalAngle;

            resultingAngle = finalAngle;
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
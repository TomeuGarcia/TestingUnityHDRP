using UnityEngine;



namespace MouseCircle
{

    public class MouseCircleTester : MonoBehaviour
    {
        private enum InputMode { Mouse, Joystick }

        [System.Serializable]
        public struct SpeedThresholds
        {
            [System.Serializable]
            private struct Beat
            {
                [SerializeField, Min(0.0f)] public float speed;
                [SerializeField] public Color color;
            }

            [SerializeField, Min(0.001f)] private float _speedDamp;
            [SerializeField, Min(0.001f)] private float _speedMinChange;
            [SerializeField] private Beat[] _thresholdBeats;
            private float _currentDampedSpeed;
            public float CurrentDampedSpeed => _currentDampedSpeed;

            public void Clear()
            {
                _currentDampedSpeed = 0.0f;
            }

            public void Update(float deltaTime, float targetSpeed)
            {
                float previousDampedSpeed = _currentDampedSpeed;

                // CHANGED: exponential interpolation gives a consistent damping
                // response over elapsed time instead of using Lerp(deltaTime * damp).
                float t = 1.0f - Mathf.Exp(-_speedDamp * deltaTime);

                _currentDampedSpeed = Mathf.Lerp(_currentDampedSpeed, targetSpeed, t);

                float dampedSpeedChange = Mathf.Abs( _currentDampedSpeed - previousDampedSpeed);
                float dampedSpeedMinChange = deltaTime * _speedMinChange;
                if (dampedSpeedChange < dampedSpeedMinChange)
                {
                    _currentDampedSpeed = Mathf.MoveTowards(previousDampedSpeed, targetSpeed, dampedSpeedMinChange);
                }
            }

            public Color GetColor()
            {
                for (int i = _thresholdBeats.Length - 1; i >= 0; --i)
                {
                    if (_thresholdBeats[i].speed < _currentDampedSpeed)
                    {
                        return _thresholdBeats[i].color;
                    }
                }
                return _thresholdBeats[0].color;
            }
        }


        [System.Serializable]
        public class Configuration
        {
            [Header("DEBUG")]
            [SerializeField, Min(10)] public int fps = 60;
            [SerializeField] public bool logReset;
            [SerializeField] public bool logSpeed;
            [SerializeField] public bool logJoystick;

            [Space(30)]
            [Header("INPUT - Mouse")]
            [SerializeField] public ClockwiseCircleInput.Modifiers modifiers_MouseInput;

            [Space(15)]
            [Header("INPUT - Joystick")]
            [SerializeField] public AnimationCurve joystickInputMagnitudeRemapCurve = AnimationCurve.Linear(0, 0, 1, 1);
            [SerializeField, Min(0.01f)] public float joystickInputDampSpeed = 1.0f;
            [Space(10)]
            [SerializeField] public ClockwiseCircleInput.Modifiers modifiers_JoystickInput;

            [Space(30)]
            [Header("ROTATION - Logic")]
            [SerializeField, Min(0.001f)] public float maxSpeed = 10.0f;
            [Space(5)]
            [SerializeField, Min(0.001f)] public float acceleration = 10.0f;
            [SerializeField, Min(0.001f)] public float deceleration = 10.0f;

            [Space(15)]
            [Header("ROTATION - View")]
            [SerializeField, Min(0.01f)] public float rotationViewDamping = 10.0f;
            [SerializeField] public SpeedThresholds speedThresholds;
        }


        [SerializeField] private InputMode _inputMode = InputMode.Mouse;
        [Space(20)]
        [SerializeField] private Transform _rotating;
        [SerializeField] private TrailRenderer _mouseTrail;
        [SerializeField] private Material _looperRendererMaterial;
        [Space(20)]
        [SerializeField] private Configuration _configuration;


        private float _currentSpeed;
        private float _accumulatedAngle;
        private ClockwiseCircleInput _clockwiseCircleInput;
        private CustomInputActions _customInputActions;
        private Vector2 _previousJoystickInput_LookInputNormalized;
        private Color _defaultLooperColor;

        private void Awake()
        {
            // CHANGED: test-only FPS selector. VSync must be disabled or it can
            // override targetFrameRate. This setting is not used as game delta time.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = _configuration.fps;

            _currentSpeed = 0.0f;
            _accumulatedAngle = 0.0f;

            _clockwiseCircleInput = new ClockwiseCircleInput();
            _clockwiseCircleInput.Initialize();

            _customInputActions = new CustomInputActions();
            _customInputActions.Enable();

            _defaultLooperColor = _looperRendererMaterial.color;
        }

        private void OnDestroy()
        {
            _customInputActions.Disable();
            SetLooperColor(_defaultLooperColor);
        }

        private void Update()
        {
            // Test only: changing this value changes the requested rendering rate.
            Application.targetFrameRate = _configuration.fps;

            // CHANGED: the only gameplay time source is Unity's frame delta time.
            float deltaTime = Time.deltaTime;

            DrawMouseTrail();
            GetInput(
                deltaTime,
                out ClockwiseCircleInput.Modifiers modifiers,
                out bool input_Cancel,
                out Vector2 input_PositionDelta
            );

            if (input_Cancel)
            {
                _currentSpeed = 0.0f;
                _clockwiseCircleInput.OnStopCheckingInput();
                _mouseTrail.Clear();
                _configuration.speedThresholds.Clear();
                UpdateLooperColor();
                return;
            }

            if (!_clockwiseCircleInput.ProcessInputIntoClockwiseAngle(modifiers, deltaTime, input_PositionDelta, out float resultingAngle))
            {
                _currentSpeed = 0.0f;
                _configuration.speedThresholds.Clear();
                if (_configuration.logReset) Debug.Log("RESET");
            }

            // CHANGED: clamp before selecting acceleration/deceleration, so the
            // decision is based on the actual target speed that will be applied.
            resultingAngle = Mathf.Min(resultingAngle, _configuration.maxSpeed);

            float acceleration = _currentSpeed > resultingAngle ? _configuration.deceleration : _configuration.acceleration;

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, resultingAngle, acceleration * deltaTime);

            // CHANGED: preserve the original tuning scale rather than redefining
            // maxSpeed. _currentSpeed is still the amount of rotation tuned for
            // one 1/30-second reference interval; scale it to this frame's duration.
            const float ReferenceDeltaTime = 1.0f / 30.0f;

            _accumulatedAngle = Mathf.Repeat(_accumulatedAngle + _currentSpeed * (deltaTime / ReferenceDeltaTime), 360.0f);

            UpdateView(deltaTime);

            if (_configuration.logSpeed)
            {
                Debug.Log(
                    $"CURRENT SPEED: {_currentSpeed}      " +
                    $"CURRENT DAMPED SPEED: " +
                    $"{_configuration.speedThresholds.CurrentDampedSpeed}"
                );
            }
        }

        private void UpdateView(float deltaTime)
        {
            Quaternion desiredRotation = Quaternion.AngleAxis(_accumulatedAngle, Vector3.up);

            // CHANGED: exponential damping makes visual follow-through consistent
            // over elapsed time at different frame rates.
            float rotationT = 1.0f - Mathf.Exp(-_configuration.rotationViewDamping * deltaTime);

            _rotating.rotation = Quaternion.Lerp(_rotating.rotation, desiredRotation, rotationT);

            _configuration.speedThresholds.Update(deltaTime, _currentSpeed);
            UpdateLooperColor();
        }

        private void GetInput(float deltaTime, out ClockwiseCircleInput.Modifiers modifiers, out bool cancel, out Vector2 positionDelta)
        {
            modifiers = null;
            cancel = false;
            positionDelta = Vector2.zero;

            if (_inputMode == InputMode.Mouse)
            {
                modifiers = _configuration.modifiers_MouseInput;
                cancel = !Input.GetKey(KeyCode.Mouse0) || Input.GetKeyDown(KeyCode.Mouse0);
                positionDelta = Input.mousePositionDelta;
            }
            else if (_inputMode == InputMode.Joystick)
            {
                modifiers = _configuration.modifiers_JoystickInput;

                Vector2 lookInput = _customInputActions.Default.Look_Joystick.ReadValue<Vector2>();
                float lookInputMagnitude = lookInput.magnitude;
                Vector2 lookInputNormalized = lookInput;
                if (lookInputMagnitude > 0.0001f)
                {
                    lookInputNormalized = lookInput / lookInputMagnitude;
                }

                cancel = lookInputMagnitude < 0.95f;
                if (cancel)
                {
                    _previousJoystickInput_LookInputNormalized = Vector2.zero;
                }
                else
                {
                    if (_previousJoystickInput_LookInputNormalized.sqrMagnitude < 0.001f)
                    {
                        _previousJoystickInput_LookInputNormalized = lookInputNormalized;
                    }
                }

                // CHANGED: frame-rate-consistent exponential smoothing of stick direction.
                float joystickT = 1.0f - Mathf.Exp( -_configuration.joystickInputDampSpeed * deltaTime);

                lookInputNormalized = Vector2.Lerp(_previousJoystickInput_LookInputNormalized, lookInputNormalized, joystickT);

                positionDelta = lookInputNormalized - _previousJoystickInput_LookInputNormalized;
                float positionDeltaMagnitude = positionDelta.magnitude;

                if (positionDeltaMagnitude < 0.001f)
                {
                    cancel = true;
                }
                else
                {
                    Vector2 positionDeltaDirection = positionDelta / positionDeltaMagnitude;
                    float remappedPositionDeltaMagnitude = _configuration.joystickInputMagnitudeRemapCurve.Evaluate(positionDeltaMagnitude);

                    // NEW: scale turning input by the stick's actual deflection.
                    // The existing 0.95 threshold remains the activation point:
                    // 0.95 -> 0 multiplier, 1.0 -> full multiplier.
                    float joystickMagnitudeMultiplier = Mathf.Clamp01(
                        (lookInputMagnitude - 0.95f) / (1.0f - 0.95f)
                    );

                    remappedPositionDeltaMagnitude *= joystickMagnitudeMultiplier;

                    positionDelta = positionDeltaDirection * remappedPositionDeltaMagnitude;

                    if (_configuration.logJoystick)
                    {
                        Debug.Log(
                            $"Joystick Delta Magnitude: {positionDeltaMagnitude} " +
                            $"---> {remappedPositionDeltaMagnitude} " +
                            $"(Stick: {lookInputMagnitude}, Multiplier: {joystickMagnitudeMultiplier})"
                        );
                    }
                }

                _previousJoystickInput_LookInputNormalized = lookInputNormalized;
            }
        }

        private void DrawMouseTrail()
        {
            if (_inputMode == InputMode.Mouse)
            {
                Vector3 mouseWorldPosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                mouseWorldPosition.y = -1.0f;
                _mouseTrail.transform.position = mouseWorldPosition;
            }
            else if (_inputMode == InputMode.Joystick)
            {
                Vector2 lookInput = _customInputActions.Default.Look_Joystick.ReadValue<Vector2>();
                Vector3 joystickWorldPosition = new Vector3(lookInput.x, -1.0f, lookInput.y);
                _mouseTrail.transform.position = joystickWorldPosition;
            }
        }

        private void UpdateLooperColor()
        {
            Color currentColor = _configuration.speedThresholds.GetColor();
            SetLooperColor(currentColor);
        }

        private void SetLooperColor(Color color)
        {
            _looperRendererMaterial.SetColor("_Color", color);
        }
    }


}
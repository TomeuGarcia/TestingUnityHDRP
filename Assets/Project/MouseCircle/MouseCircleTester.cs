using UnityEngine;



namespace MouseCircle
{

    public class MouseCircleTester : MonoBehaviour
    {
        private enum InputMode { Mouse, Joystick }

        [SerializeField] private InputMode _inputMode = InputMode.Mouse;
        [SerializeField] private AnimationCurve _joystickMagnitudeRemapCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [Space(20)]
        [SerializeField] private Transform _rotating;
        [SerializeField] private TrailRenderer _mouseTrail;
        [SerializeField] private int _fps = 30;
        [Space(20)]
        [SerializeField] private ClockwiseCircleInput.Modifiers _modifiers_MouseInput;
        [Space(10)]
        [SerializeField] private ClockwiseCircleInput.Modifiers _modifiers_JoystickInput;
        [Space(50)]
        [SerializeField, Min(0.001f)] private float _maxSpeed = 10.0f;
        [SerializeField, Min(0.001f)] private float _acceleration = 10.0f;
        


        private float _currentSpeed;
        private float _accumulatedAngle;
        private ClockwiseCircleInput _clockwiseCircleInput;
        private CustomInputActions _customInputActions;
        private Vector2 _previousJoystickInput_LookInputNormalized;


        private void Awake()
        {
            QualitySettings.vSyncCount = 1;

            _currentSpeed = 0.0f;
            _accumulatedAngle = 0.0f;

            _clockwiseCircleInput = new ClockwiseCircleInput();
            _clockwiseCircleInput.Initialize();

            _customInputActions = new CustomInputActions();
            _customInputActions.Enable();
        }

        private void OnDestroy()
        {
            _customInputActions.Disable();
        }

        void Update()
        {
            Application.targetFrameRate = _fps;

            DrawMouseTrail();
            GetInput(out ClockwiseCircleInput.Modifiers modifiers, out bool input_Cancel, out Vector2 input_PositionDelta);

            if (input_Cancel)
            {
                _currentSpeed = 0.0f;
                _clockwiseCircleInput.OnStopCheckingInput();
                _mouseTrail.Clear();
                return;
            }

            float deltaTime = Time.deltaTime;
            if (!_clockwiseCircleInput.ProcessInputIntoClockwiseAngle(modifiers, deltaTime, input_PositionDelta, out float resultingAngle))
            {
                _currentSpeed = 0.0f;
                Debug.Log("RESET");
            }

            resultingAngle = Mathf.Min(resultingAngle, _maxSpeed);
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, resultingAngle, _acceleration * deltaTime);
            float extraAngleToAdd = _currentSpeed;

            float newAccumulatedAngle = (_accumulatedAngle + extraAngleToAdd + 360.0f) % 360.0f;

            _accumulatedAngle = newAccumulatedAngle;
            _rotating.rotation = Quaternion.AngleAxis(newAccumulatedAngle, Vector3.up);

            Debug.Log($"CURRENT SPEED: {_currentSpeed}");
        }


        private void GetInput(out ClockwiseCircleInput.Modifiers modifiers, out bool cancel, out Vector2 positionDelta)
        {
            modifiers = null;
            cancel = false;
            positionDelta = Vector2.zero;

            if (_inputMode == InputMode.Mouse)
            {
                modifiers = _modifiers_MouseInput;
                cancel = !Input.GetKey(KeyCode.Mouse0) || Input.GetKeyDown(KeyCode.Mouse0);
                positionDelta = Input.mousePositionDelta;
            }
            else if (_inputMode == InputMode.Joystick)
            {
                modifiers = _modifiers_JoystickInput;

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
                    if (_previousJoystickInput_LookInputNormalized.sqrMagnitude < 0.001)
                    {
                        _previousJoystickInput_LookInputNormalized = lookInputNormalized;
                    }
                }

                positionDelta = (lookInputNormalized - _previousJoystickInput_LookInputNormalized);
                float positionDeltaMagnitude = positionDelta.magnitude;
                if (positionDeltaMagnitude < 0.001f)
                {
                    cancel = true;
                }
                else
                {
                    Debug.Log("positionDeltaMagnitude: " + positionDeltaMagnitude);
                    Vector2 positionDeltaDirection = positionDelta / positionDeltaMagnitude;
                    positionDelta = positionDeltaDirection * _joystickMagnitudeRemapCurve.Evaluate(positionDeltaMagnitude);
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
    }


}
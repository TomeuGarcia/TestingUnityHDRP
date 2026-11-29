using UnityEngine;



namespace MouseCircle
{

    public class MouseCircleTester : MonoBehaviour
    {
        [SerializeField] private Transform _rotating;
        [SerializeField] private TrailRenderer _mouseTrail;
        [SerializeField] private int _fps = 30;
        [Space(20)]
        [SerializeField] private ClockwiseCircleInput.Configuration _mouseConfig_ClockwiseCircleInput;
        [Space(50)]
        [SerializeField, Min(0.001f)] private float _maxSpeed = 10.0f;
        [SerializeField, Min(0.001f)] private float _acceleration = 10.0f;

        private float _currentSpeed;
        private float _accumulatedAngle;
        private ClockwiseCircleInput _clockwiseCircleInput;


        private void Awake()
        {
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = _fps;

            _currentSpeed = 0.0f;
            _accumulatedAngle = 0.0f;

            _clockwiseCircleInput = new ClockwiseCircleInput();
            _clockwiseCircleInput.Initialize(_mouseConfig_ClockwiseCircleInput);
        }

        void Update()
        {
            DrawMouseTrail();
            if (!Input.GetKey(KeyCode.Mouse0) || Input.GetKeyDown(KeyCode.Mouse0))
            {
                _currentSpeed = 0.0f;
                _clockwiseCircleInput.OnStopCheckingInput();
                _mouseTrail.Clear();
                return;
            }

            Vector2 rawInputMouse_PositionDelta = Input.mousePositionDelta;
            if (!_clockwiseCircleInput.ProcessInputIntoClockwiseAngle(Time.deltaTime, rawInputMouse_PositionDelta, out float resultingAngle))
            {
                _currentSpeed = 0.0f;
                Debug.Log("RESET");
            }

            resultingAngle = Mathf.Min(resultingAngle, _maxSpeed);
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, resultingAngle, _acceleration * Time.deltaTime); // deltaTime ?
            float extraAngleToAdd = _currentSpeed;

            float newAccumulatedAngle = (_accumulatedAngle + extraAngleToAdd + 360.0f) % 360.0f;

            _accumulatedAngle = newAccumulatedAngle;
            _rotating.rotation = Quaternion.AngleAxis(newAccumulatedAngle, Vector3.up);

            Debug.Log($"CURRENT SPEED: {_currentSpeed}");
        }


        private void DrawMouseTrail()
        {
            Vector3 mouseWorldPosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            mouseWorldPosition.y = -1.0f;
            _mouseTrail.transform.position = mouseWorldPosition;
        }
    }


}
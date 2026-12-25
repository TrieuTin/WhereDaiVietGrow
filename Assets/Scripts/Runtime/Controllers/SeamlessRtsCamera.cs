using UnityEngine;
using UnityEngine.EventSystems;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Controllers
{
    /// <summary>
    /// Seamless RTS / Cozy Village camera inspired by Where Kingdoms Grow:
    /// Smoothly zooms from a valley-wide overview (74m) all the way down to shoulder-level beside a villager (5.5m),
    /// with WASD/Arrow/MMB pan, Q/E/RMB orbit, and Follow-Villager mode.
    /// </summary>
    public class SeamlessRtsCamera : MonoBehaviour
    {
        public float MinDistance = 5.5f;
        public float MaxDistance = 74f;
        public float TargetDistance = 26f;
        public float TargetYaw = 35f;
        public float PanSpeedMultiplier { get; set; } = 1.0f;

        private Vector3 _targetFocus;
        private float _currentDistance;
        private float _currentYaw;
        private Vector3 _currentFocus;
        private Transform _followTarget;
        private WorldGrid _grid;
        private Vector3 _lastMousePos;
        private bool _draggingOrbit;
        private bool _draggingPan;

        public bool IsFollowing => _followTarget != null;
        public Vector3 CurrentFocusPosition => _currentFocus;

        public void Initialize(WorldGrid grid)
        {
            _grid = grid;
            float c = WorldGrid.WorldSize * 0.5f;
            float h = grid != null ? grid.SampleHeight(c, c) : 4f;
            _targetFocus = new Vector3(c, h, c);
            _currentFocus = _targetFocus;
            _currentDistance = TargetDistance;
            _currentYaw = TargetYaw;
            ApplyCameraTransform();
        }

        public void FocusOn(Vector3 worldPos, float? zoomDistance = null)
        {
            _followTarget = null;
            _targetFocus = worldPos;
            if (zoomDistance.HasValue)
                TargetDistance = Mathf.Clamp(zoomDistance.Value, MinDistance, MaxDistance);
        }

        public void FollowTransform(Transform target)
        {
            _followTarget = target;
            if (target != null)
                TargetDistance = Mathf.Clamp(TargetDistance, MinDistance, 14f);
        }

        public void StopFollowing()
        {
            _followTarget = null;
        }

        private void Update()
        {
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            float dt = Time.unscaledDeltaTime;

            // Keyboard Pan (cancels Follow mode smoothly)
            float hIn = 0f;
            float vIn = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) vIn += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) vIn -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) hIn += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) hIn -= 1f;

            if (Mathf.Abs(hIn) > 0.01f || Mathf.Abs(vIn) > 0.01f)
            {
                _followTarget = null;
                Vector3 fwd = Quaternion.Euler(0f, _currentYaw, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, _currentYaw, 0f) * Vector3.right;
                float panMult = Mathf.Clamp(PanSpeedMultiplier, 0.25f, 3.0f);
                float panSpeed = Mathf.Lerp(10f, 52f, Mathf.InverseLerp(MinDistance, MaxDistance, _currentDistance)) * panMult;
                _targetFocus += (fwd * vIn + right * hIn).normalized * (panSpeed * dt);
            }

            // Orbit via Q / E
            if (Input.GetKey(KeyCode.Q)) TargetYaw -= 75f * dt;
            if (Input.GetKey(KeyCode.E)) TargetYaw += 75f * dt;

            // Mouse Right-drag Orbit & Middle-drag Pan
            if (!pointerOverUi)
            {
                if (Input.GetMouseButtonDown(1)) { _draggingOrbit = true; _lastMousePos = Input.mousePosition; }
                if (Input.GetMouseButtonDown(2)) { _draggingPan = true; _lastMousePos = Input.mousePosition; _followTarget = null; }
            }
            if (Input.GetMouseButtonUp(1)) _draggingOrbit = false;
            if (Input.GetMouseButtonUp(2)) _draggingPan = false;

            Vector3 mouseDelta = Input.mousePosition - _lastMousePos;
            _lastMousePos = Input.mousePosition;

            if (_draggingOrbit)
            {
                TargetYaw += mouseDelta.x * 0.28f;
            }
            if (_draggingPan)
            {
                Vector3 fwd = Quaternion.Euler(0f, _currentYaw, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, _currentYaw, 0f) * Vector3.right;
                float panMult = Mathf.Clamp(PanSpeedMultiplier, 0.25f, 3.0f);
                float dragScale = _currentDistance * 0.0022f * panMult;
                _targetFocus -= (right * mouseDelta.x + fwd * mouseDelta.y) * dragScale;
            }

            // Seamless Zoom (hold Shift while placing to rotate instead of zooming)
            if (!pointerOverUi && !Input.GetKey(KeyCode.LeftShift))
            {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    float factor = Mathf.Pow(0.86f, scroll);
                    TargetDistance = Mathf.Clamp(TargetDistance * factor, MinDistance, MaxDistance);
                }
            }

            // Follow Villager smoothly!
            if (_followTarget != null)
            {
                _targetFocus = _followTarget.position + new Vector3(0f, 1.2f, 0f);
            }
            else
            {
                _targetFocus.x = Mathf.Clamp(_targetFocus.x, 12f, WorldGrid.WorldSize - 12f);
                _targetFocus.z = Mathf.Clamp(_targetFocus.z, 12f, WorldGrid.WorldSize - 12f);
                _targetFocus.y = _grid != null ? Mathf.Max(WorldGrid.WaterLevel, _grid.SampleHeight(_targetFocus.x, _targetFocus.z)) : 4f;
            }

            float damp = 1f - Mathf.Exp(-10f * dt);
            _currentFocus = Vector3.Lerp(_currentFocus, _targetFocus, damp);
            _currentDistance = Mathf.Lerp(_currentDistance, TargetDistance, damp);
            _currentYaw = Mathf.LerpAngle(_currentYaw, TargetYaw, damp);

            ApplyCameraTransform();
        }

        private void ApplyCameraTransform()
        {
            // Dynamic pitch: cozy low 20° angle when zoomed right down to villagers -> 58° tactical overview when zoomed out!
            float zoomT = Mathf.InverseLerp(MinDistance, MaxDistance, _currentDistance);
            float pitch = Mathf.Lerp(20f, 58f, Mathf.SmoothStep(0f, 1f, zoomT));

            Quaternion rot = Quaternion.Euler(pitch, _currentYaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_currentDistance);
            Vector3 desiredPos = _currentFocus + offset;

            if (_grid != null)
            {
                float groundH = _grid.SampleHeight(desiredPos.x, desiredPos.z);
                if (desiredPos.y < groundH + 1.8f)
                    desiredPos.y = groundH + 1.8f;
            }

            transform.position = desiredPos;
            transform.LookAt(_currentFocus + new Vector3(0f, Mathf.Lerp(1.1f, 0f, zoomT), 0f));
        }
    }
}

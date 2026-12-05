using UnityEngine;
using UnityEngine.InputSystem;

namespace HK416Simulator
{
    public class TouchPlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 7.0f;
        [SerializeField] private float turnSpeed = 10.0f;
        private Vector2 _startTouch;
        private Vector2 _moveDir;

        private void Update()
        {
            ReadInput();
            if (_moveDir.sqrMagnitude > 0.001f)
            {
                Vector3 worldMove = new Vector3(_moveDir.x, 0f, _moveDir.y);
                transform.position += worldMove * (moveSpeed * Time.deltaTime);
                Quaternion targetRot = Quaternion.LookRotation(worldMove, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
            }
        }

        private void ReadInput()
        {
            _moveDir = Vector2.zero;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                Vector2 pos = Touchscreen.current.primaryTouch.position.ReadValue();
                if (Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                    _startTouch = pos;
                Vector2 delta = pos - _startTouch;
                if (delta.sqrMagnitude > 64f)
                    _moveDir = Vector2.ClampMagnitude(delta / 120f, 1f);
            }
            else if (Keyboard.current != null)
            {
                float x = (Keyboard.current.dKey.isPressed ? 1f : 0f) - (Keyboard.current.aKey.isPressed ? 1f : 0f);
                float z = (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f);
                _moveDir = Vector2.ClampMagnitude(new Vector2(x, z), 1f);
            }
        }
    }
}

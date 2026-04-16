using UnityEngine;
using UnityEngine.InputSystem;

namespace LevelSelect
{
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 10f;
        private Vector2 _moveInput;

        // This is called by the PlayerInput component or a Joystick UI
        public void OnMove(InputAction.CallbackContext context)
        {
            _moveInput = context.ReadValue<Vector2>();
        }

        // Helper for Joystick UI to call directly
        public void UpdateMoveInput(Vector2 input)
        {
            _moveInput = input;
        }

        void Update()
        {
            // Move the capsule in 3D space (X and Z axes)
            Vector3 move = new Vector3(_moveInput.x, 0, _moveInput.y);
            transform.Translate(move * (moveSpeed * Time.deltaTime), Space.World);
            
            // Rotate to look where moving
            if (move != Vector3.zero)
            {
                transform.forward = Vector3.Slerp(transform.forward, move, Time.deltaTime * 10f);
            }
        }
    }
}
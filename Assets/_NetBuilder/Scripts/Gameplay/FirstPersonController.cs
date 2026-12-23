using NetBuilder.Audio;
using NetBuilder.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NetBuilder.Gameplay
{
    /// <summary>Gerak first-person: WASD, mouse, Shift lari, Space lompat. Esc melepas kursor, klik mengunci lagi.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] Transform cameraPivot;
        // Kecepatan jalan manusia ±1,4 m/s; sedikit dilebihkan agar tidak lamban, tapi ruangan tidak terasa mengecil.
        [SerializeField] float walkSpeed = 3.2f; // 2 m/s terasa terlalu pelan saat uji coba
        [SerializeField] float sprintSpeed = 5f;
        [SerializeField] float jumpHeight = 0.8f;
        [SerializeField] float gravity = -15f;
        [SerializeField] float mouseSensitivity = 0.08f;
        [SerializeField] float stepInterval = 0.55f;

        CharacterController body;
        InputAction move, look, jump, sprint;
        float pitch, verticalVelocity, stepTimer;

        public static bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            // Project-wide actions dari Assets/InputSystem_Actions (diatur template Unity 6).
            var actions = InputSystem.actions;
            actions.FindActionMap("Player", true).Enable();
            move = actions.FindAction("Player/Move", true);
            look = actions.FindAction("Player/Look", true);
            jump = actions.FindAction("Player/Jump", true);
            sprint = actions.FindAction("Player/Sprint", true);
        }

        // Kursor dikunci/dilepas oleh MenuController; pemain hanya bergerak saat kursor terkunci (sedang bermain).
        void Update()
        {
            if (CursorLocked) Look(look.ReadValue<Vector2>());
            Move(CursorLocked ? move.ReadValue<Vector2>() : Vector2.zero, CursorLocked && jump.WasPressedThisFrame());
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Look(Vector2 delta)
        {
            // shortcut: sensitivitas diatur untuk delta mouse; stik gamepad akan terasa lambat. Tambah skala per-perangkat jika gamepad didukung.
            float s = mouseSensitivity * GameSettings.Sensitivity;
            transform.Rotate(0f, delta.x * s, 0f);
            pitch = Mathf.Clamp(pitch - delta.y * s, -85f, 85f);
            cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        void Move(Vector2 input, bool jumpPressed)
        {
            bool running = sprint.IsPressed();
            var planar = Vector3.ClampMagnitude(transform.right * input.x + transform.forward * input.y, 1f)
                         * (running ? sprintSpeed : walkSpeed);

            if (body.isGrounded)
            {
                verticalVelocity = -2f; // tetap menempel ke lantai
                if (jumpPressed) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            verticalVelocity += gravity * Time.deltaTime;

            body.Move((planar + Vector3.up * verticalVelocity) * Time.deltaTime);
            Footsteps(planar.magnitude, running);
        }

        void Footsteps(float speed, bool running)
        {
            if (!body.isGrounded || speed < 0.1f)
            {
                stepTimer = 0f;
                return;
            }
            stepTimer -= Time.deltaTime;
            if (stepTimer > 0f) return;
            AudioManager.Play(SoundId.Footstep);
            stepTimer = running ? stepInterval * 0.7f : stepInterval;
        }
    }
}

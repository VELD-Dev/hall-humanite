using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public class PlayerBehaviour : MonoBehaviour
{
    public Camera camera;
    public Rigidbody rb;
    public InteractionController interaction;
    public CompanionFollower companion;
    private GameActionMap actionMap;

    // For UI that shows or tracks the interact button (the prompt popup).
    public UnityEngine.InputSystem.InputAction InteractAction => actionMap?.Player.Interact;
    // For the recording HUD's "press [key] to stop recording" hint.
    public UnityEngine.InputSystem.InputAction EndRecordAction => actionMap?.Player.CloneEndRecord;
    // For the companion menu.
    public UnityEngine.InputSystem.InputAction MoveAction => actionMap?.Player.Move;
    public UnityEngine.InputSystem.InputAction DialogueNextAction => actionMap?.Player.DialogueNext;
    public UnityEngine.InputSystem.InputAction CompanionAction => actionMap?.Player.CompanionInteraction;

    [Header("Displacements")]
    public float moveSpeed = 5f;
    public float runSpeed = 10f;
    public float jumpHeight = 2f;
    [Tooltip("What counts as ground to jump from")]
    public LayerMask groundMask = ~0;
    private bool _running = false;
    private bool _jumpRequested = false;
    private CapsuleCollider _capsule;
    private readonly RaycastHit[] _groundHits = new RaycastHit[8];
    
    [Header("Dialogue")]
    [Tooltip("Stop walking while the dialogue box is open (bubbles do not count).")]
    public bool lockMoveInDialogue = true;
    [Tooltip("Also freeze the camera while the dialogue box is open.")]
    public bool lockLookInDialogue = false;

    [Header("Focus")]
    [Tooltip("Degrees per second the camera turns toward a focus target (e.g. Nav-E flying to its spot).")]
    public float focusTurnSpeed = 240f;

    [Header("Camera Look")]
    [Tooltip("Degrees per pixel of mouse movement")]
    [FormerlySerializedAs("lookSensitivity")] public float mouseSensitivity = 0.1f;
    [Tooltip("Max turn speed in degrees/second at full stick deflection")]
    public float gamepadSensitivity = 180f;
    [Tooltip("1 = linear, 2-3 = finer control near the center of the stick")]
    [Range(1f, 3f)] public float gamepadResponseCurve = 2f;
    public bool invertY = false;
    [Range(-90f, 0f)] public float minPitch = -80f; // looking up
    [Range(0f, 90f)] public float maxPitch = 80f;   // looking down

    private float yaw;
    private float pitch;
    private Transform focusTarget;

    // True while a cutscene-like moment holds the controls (see BeginFocus).
    public bool IsFocusing => focusTarget != null;

    // Blocks every control and turns the camera toward `target` until EndFocus.
    // Used by companion zones while Nav-E flies to its spot and talks.
    public void BeginFocus(Transform target)
    {
        focusTarget = target;
        _jumpRequested = false;
        if (CompanionMenuView.IsOpen)
        {
            CompanionMenuView.Active.Close();
        }
    }

    // Gives the controls back. With a target, only if that is still the one in focus.
    public void EndFocus(Transform target = null)
    {
        if (target == null || focusTarget == target)
        {
            focusTarget = null;
        }
    }

    void Awake()
    {
        actionMap = new GameActionMap();
        actionMap.Player.Interact.performed += Interact;
        actionMap.Player.CompanionInteraction.performed += TalkToCatpanion;
        actionMap.Player.DialogueNext.performed += DialogueNextOrJump;
        actionMap.Player.CloneEndRecord.performed += EndCloneTake;

        _capsule = GetComponentInChildren<CapsuleCollider>();

        // the body only turns through the look code: collisions must not tip or spin it
        rb.constraints |= RigidbodyConstraints.FreezeRotation;

        if (interaction == null)
        {
            interaction = GetComponent<InteractionController>();
        }
    }

    void OnEnable()
    {
        actionMap.Player.Enable();
        LockCursor();
        
    }

    void OnDisable()
    {
        actionMap.Player.Disable();
        UnlockCursor();
    }

    void OnDestroy()
    {
        actionMap.Player.Interact.performed -= Interact;
        actionMap.Player.CompanionInteraction.performed -= TalkToCatpanion;
        actionMap.Player.DialogueNext.performed -= DialogueNextOrJump;
        actionMap.Player.CloneEndRecord.performed -= EndCloneTake;
        actionMap.Dispose();
    }
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // start from whatever orientation the camera has in the scene
        var euler = transform.localEulerAngles;
        yaw = euler.y;
        pitch = Mathf.DeltaAngle(0f, euler.x); // remap 0..360 to -180..180
    }

    // Update is called once per frame
    void Update()
    {
        // In a browser the mouse is only captured after a click, and Esc releases it:
        // a click on the game captures it again.
        if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null
            && Mouse.current.leftButton.wasPressedThisFrame)
        {
            LockCursor();
        }

        if (focusTarget != null)
        {
            TurnTowardFocus();
            return;
        }

        if (lockLookInDialogue && InDialogue)
        {
            return;
        }

        var input = ReadLookInput();

        yaw += input.x;
        pitch += invertY ? input.y : -input.y;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        // build rotation from yaw/pitch only, so roll can never creep in
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        camera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
    
    void TurnTowardFocus()
    {
        var direction = focusTarget.position - camera.transform.position;
        var flat = new Vector2(direction.x, direction.z).magnitude;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var wantedYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        var wantedPitch = Mathf.Clamp(-Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg, minPitch, maxPitch);
        var step = focusTurnSpeed * Time.deltaTime;
        yaw = Mathf.MoveTowardsAngle(yaw, wantedYaw, step);
        pitch = Mathf.MoveTowards(pitch, wantedPitch, step);

        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        camera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // Returns the rotation delta (in degrees) to apply this frame
    Vector2 ReadLookInput()
    {
        var look = actionMap.Player.Look;
        var raw = look.ReadValue<Vector2>();

        if (look.activeControl?.device is Gamepad)
        {
            // stick is a -1..1 position, not a delta: treat it as a turn rate
            float magnitude = Mathf.Clamp01(raw.magnitude);
            if (magnitude <= 0f) return Vector2.zero;
            var curved = raw / raw.magnitude * Mathf.Pow(magnitude, gamepadResponseCurve);
            return curved * (gamepadSensitivity * Time.deltaTime);
        }

        // mouse delta is already "movement this frame", so no deltaTime
        return raw * mouseSensitivity;
    }

    void FixedUpdate()
    {
        // Drive the horizontal velocity every step, input or not. MovePosition teleported the
        // body into walls; the push back out left a velocity nothing cancelled, so the player
        // kept sliding. Setting it each step lets walls stop us and erases any leftover push.
        // Vertical velocity is left alone for gravity and jumps.
        // in a dialogue the player stands still (gravity still applies)
        // the companion menu uses the move input to pick entries
        var input = (lockMoveInDialogue && InDialogue) || CompanionMenuView.IsOpen || focusTarget != null
            ? Vector2.zero
            : actionMap.Player.Move.ReadValue<Vector2>();
        var direction = transform.right * input.x + transform.forward * input.y;
        direction.y = 0f;
        var horizontal = Vector3.ClampMagnitude(direction, 1f) * (_running ? runSpeed : moveSpeed);
        rb.linearVelocity = new Vector3(horizontal.x, rb.linearVelocity.y, horizontal.z);

        if (_jumpRequested)
        {
            _jumpRequested = false;
            if (IsGrounded())
            {
                Jump();
            }
        }
    }

    // The dialogue box is up (not a bubble).
    static bool InDialogue => DialogueRunner.Active != null && DialogueRunner.Active.IsPlaying;

    // The DialogueRunner gets this key first. IsBusy also covers the short lockout after a
    // dialogue closes, so the press that dismisses the last line does not jump as well.
    void DialogueNextOrJump(InputAction.CallbackContext ctx)
    {
        if (CompanionMenuView.IsOpen)
        {
            CompanionMenuView.Active.Confirm();
            return;
        }

        if (DialogueRunner.IsBusy || focusTarget != null)
        {
            return;
        }

        _jumpRequested = true;
    }

    void Jump()
    {
        // v = sqrt(2gh) peaks exactly at jumpHeight
        var velocity = rb.linearVelocity;
        velocity.y = Mathf.Sqrt(2f * -Physics.gravity.y * jumpHeight);
        rb.linearVelocity = velocity;
    }

    bool IsGrounded()
    {
        if (_capsule == null)
        {
            return false;
        }

        // a slightly narrower sphere at the feet, swept a few centimetres down
        var bounds = _capsule.bounds;
        var radius = bounds.extents.x * 0.9f;
        var origin = new Vector3(bounds.center.x, bounds.min.y + radius + 0.05f, bounds.center.z);
        var count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, _groundHits, 0.15f,
            groundMask, QueryTriggerInteraction.Ignore);

        for (var i = 0; i < count; i++)
        {
            if (!_groundHits[i].collider.transform.IsChildOf(transform))
            {
                return true;
            }
        }

        return false;
    }

    void Interact(InputAction.CallbackContext ctx)
    {
        // interact with the object the player is standing in front of, if any
        if (interaction != null && !CompanionMenuView.IsOpen && focusTarget == null)
        {
            interaction.TryInteract();
        }
    }

    // Ends the clone take being recorded (or cancels an armed plate), wherever the player is.
    void EndCloneTake(InputAction.CallbackContext ctx)
    {
        if (focusTarget != null)
        {
            return;
        }

        // the menu's back button comes first
        if (CompanionMenuView.IsOpen)
        {
            CompanionMenuView.Active.Close();
            return;
        }

        if (ClonePuzzle.Active != null)
        {
            ClonePuzzle.Active.StopTake();
        }
    }

    // Opens (or closes) the companion menu. Not during a dialogue.
    void TalkToCatpanion(InputAction.CallbackContext ctx)
    {
        if (CompanionMenuView.Active != null && focusTarget == null
            && (CompanionMenuView.IsOpen || !DialogueRunner.IsBusy))
        {
            CompanionMenuView.Active.Toggle();
        }
    }

    void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
    }
    
    void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
    }

    void RunAction(InputAction.CallbackContext ctx)
    {
        if (ctx.phase == InputActionPhase.Performed)
        {
            _running = false;
        }
        else if (ctx.phase == InputActionPhase.Started)
        {
            _running = true;
        }
    }
}

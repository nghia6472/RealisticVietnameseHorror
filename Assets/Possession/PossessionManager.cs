using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UHFPS.Input;
using UHFPS.Runtime;

public class PossessionManager : MonoBehaviour
{
    public static PossessionManager Instance { get; private set; }

    [Header("Possession")]
    public float PossessRange = 4f;
    public LayerMask HostMask;
    public LayerMask BlockMask;
    public string PossessPrompt = "Nhập hồn";

    [Header("Hands")]
    public Transform HandsHolder;
    public Material GhostHandsMaterial;

    [HideInInspector]
    public Renderer[] HandRenderers;
    private Material[][] baseHandMaterials;

    public PossessableHost Current { get; private set; }
    public bool IsGhost => Current == null;

    private PlayerManager Player => PlayerManager.Instance;
    private PlayerStateMachine Machine => Player.PlayerStateMachine;

    private float baseWalk, baseRun, baseCrouch, baseJump;
    private PlayerStateMachine.ControllerState baseStanding, baseCrouching;

    private PossessableHost lookedHost;
    private bool wasUseHeld;
    private Coroutine interactRoutine;

    private void Awake() => Instance = this;

    private void Start()
    {
        var b = Machine.PlayerBasicSettings;
        baseWalk = b.WalkSpeed; baseRun = b.RunSpeed;
        baseCrouch = b.CrouchSpeed; baseJump = b.JumpHeight;
        baseStanding = Machine.StandingState;
        baseCrouching = Machine.CrouchingState;

        if (HandsHolder != null)
        {
            HandRenderers = HandsHolder.GetComponentsInChildren<Renderer>(true);
        }

        if (HandRenderers != null && HandRenderers.Length > 0)
        {
            baseHandMaterials = new Material[HandRenderers.Length][];
            for (int i = 0; i < HandRenderers.Length; i++)
            {
                if (HandRenderers[i] != null)
                    baseHandMaterials[i] = HandRenderers[i].sharedMaterials;
            }
        }

        EnterGhostMode();
    }

    private void Update()
    {
        bool useHeld = InputManager.ReadButton(Controls.USE);
        bool usePressed = useHeld && !wasUseHeld;
        wasUseHeld = useHeld;

        if (IsGhost)
        {
            UpdateLookedHost();
            if (usePressed && lookedHost != null) Possess(lookedHost);
        }
        else if (Keyboard.current.gKey.wasPressedThisFrame
                 && !Player.ExamineController.IsExamining)
        {
            Release();
        }
    }

    private void UpdateLookedHost()
    {
        PossessableHost found = null;
        var cam = Player.MainCamera.transform;

        if (Physics.Raycast(cam.position, cam.forward, out var hit, PossessRange,
            HostMask | BlockMask, QueryTriggerInteraction.Ignore))
        {
            found = hit.collider.GetComponentInParent<PossessableHost>();
            if (found != null && !found.Unlocked) found = null;
        }

        if (found == lookedHost) return;
        lookedHost = found;

        var panel = GameManager.Instance.InteractInfoPanel;
        if (lookedHost == null) { panel.HideInfo(); return; }

        InteractContext use = new()
        {
            InputAction = Player.InteractController.UseAction,
            InteractName = PossessPrompt
        };
        panel.ShowInfo(new()
        {
            ObjectName = lookedHost.DisplayName,
            Contexts = new[] { use }
        });
    }

    public void Possess(PossessableHost host)
    {
        Current = host;
        lookedHost = null;
        GameManager.Instance.InteractInfoPanel.HideInfo();
        host.OnPossessed();

        Machine.ControllerEnabled = false;
        Player.transform.position = host.transform.position;
        Machine.Motion = Vector3.zero;
        Machine.ControllerEnabled = true;
        Player.LookController.LookRotation.x = host.transform.eulerAngles.y;
        Player.LookController.LookRotation.y = 0f;

        var b = Machine.PlayerBasicSettings;
        b.WalkSpeed = host.WalkSpeed; b.RunSpeed = host.RunSpeed;
        b.CrouchSpeed = host.CrouchSpeed; b.JumpHeight = host.JumpHeight;
        Machine.StandingState = host.Standing;
        Machine.CrouchingState = host.Crouching;
        Machine.SetStateEnabled(PlayerStateMachine.RUN_STATE, host.CanRun);
        Machine.SetStateEnabled(PlayerStateMachine.JUMP_STATE, host.CanJump);
        Machine.SetStateEnabled(PlayerStateMachine.CROUCH_STATE, host.CanCrouch);
        Machine.ToStandingPose();
        Machine.ChangeState(PlayerStateMachine.IDLE_STATE);

        Player.PlayerItems.IsItemsUsable = true;
        Player.PlayerHealth.IsInvisibleToEnemies = false;
        Player.PlayerHealth.IsInvisibleToAllies = false;
        
        SetHands(host.HandsMaterials);

        if (interactRoutine != null) StopCoroutine(interactRoutine);
        interactRoutine = StartCoroutine(EnableInteractWhenUseReleased());
    }

    public void Release()
    {
        if (Current == null) return;
        var host = Current;
        Current = null;

        Vector3 pos = Player.transform.position;
        Quaternion rot = Quaternion.Euler(0, Player.LookController.LookRotation.x, 0);
        host.OnReleased(pos, rot);

        Machine.ControllerEnabled = false;
        Player.transform.position = pos + rot * Vector3.back * 0.6f;
        Machine.ControllerEnabled = true;

        EnterGhostMode();
    }

    private IEnumerator EnableInteractWhenUseReleased()
    {
        yield return null;
        while (InputManager.ReadButton(Controls.USE)) yield return null;
        if (!IsGhost) Player.InteractController.enabled = true;
    }

    private void EnterGhostMode()
    {
        if (interactRoutine != null) StopCoroutine(interactRoutine);

        var b = Machine.PlayerBasicSettings;
        b.WalkSpeed = baseWalk; b.RunSpeed = baseRun;
        b.CrouchSpeed = baseCrouch; b.JumpHeight = baseJump;
        Machine.StandingState = baseStanding;
        Machine.CrouchingState = baseCrouching;
        Machine.SetStateEnabled(PlayerStateMachine.RUN_STATE, true);
        Machine.SetStateEnabled(PlayerStateMachine.JUMP_STATE, true);
        Machine.SetStateEnabled(PlayerStateMachine.CROUCH_STATE, true);
        Machine.ToStandingPose();

        Player.InteractController.ResetInteract();
        Player.InteractController.enabled = false;

        Player.PlayerItems.DeactivateCurrentItem();
        Player.PlayerItems.IsItemsUsable = false;

        Player.PlayerHealth.IsInvisibleToEnemies = true;
        Player.PlayerHealth.IsInvisibleToAllies = true;

        SetHands(GhostHandsMaterial);
    }

    private void SetHands(Material singleMat)
    {
        if (HandRenderers == null) return;

        for (int i = 0; i < HandRenderers.Length; i++)
        {
            if (HandRenderers[i] == null) continue;

            if (singleMat == null)
            {
                if (baseHandMaterials != null && i < baseHandMaterials.Length)
                    HandRenderers[i].sharedMaterials = baseHandMaterials[i];
                continue;
            }

            Material[] mats = new Material[HandRenderers[i].sharedMaterials.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                mats[m] = singleMat;
            }
            HandRenderers[i].sharedMaterials = mats;
        }
    }

    private void SetHands(Material[] customMats)
    {
        if (HandRenderers == null) return;

        for (int i = 0; i < HandRenderers.Length; i++)
        {
            if (HandRenderers[i] == null) continue;

            if (customMats == null || customMats.Length == 0)
            {
                if (baseHandMaterials != null && i < baseHandMaterials.Length)
                    HandRenderers[i].sharedMaterials = baseHandMaterials[i];
                continue;
            }

            HandRenderers[i].sharedMaterials = customMats;
        }
    }
}
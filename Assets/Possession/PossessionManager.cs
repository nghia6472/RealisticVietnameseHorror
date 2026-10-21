using System;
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
    [Tooltip("Thời gian (giây) phải giữ nút tương tác để nhập hồn vào NPC.")]
    public float HoldToPossessDuration = 1f;

    [Header("Hồn (Currency)")]
    [Tooltip("Số hồn người chơi hiện có, thu thập được từ việc giải đố.")]
    public int Souls = 0;

    public event Action<int> OnSoulsChanged;

    public bool HasEnoughSoulsFor(PossessableHost host) => host != null && Souls >= host.SoulCost;

    [Header("Hands")]
    public Transform HandsHolder;
    public Material GhostHandsMaterial;

    [HideInInspector]
    public Renderer[] HandRenderers;
    private Material[][] baseHandMaterials;

    public PossessableHost Current { get; private set; }
    public bool IsGhost => Current == null;

    private float possessionEndTime = -1f;

    public float PossessionTimeRemaining
    {
        get
        {
            if (IsGhost || possessionEndTime < 0f) return -1f;
            return Mathf.Max(0f, possessionEndTime - Time.time);
        }
    }

    private PlayerManager Player => PlayerManager.Instance;
    private PlayerStateMachine Machine => Player.PlayerStateMachine;

    private float baseWalk, baseRun, baseCrouch, baseJump;
    private PlayerStateMachine.ControllerState baseStanding, baseCrouching;

    private PossessableHost lookedHost;
    private Coroutine interactRoutine;
    private Coroutine possessionTimerRoutine;

    private PossessableHost holdTarget;
    private float possessHoldTimer;

    public float PossessHoldProgress => HoldToPossessDuration > 0f ? Mathf.Clamp01(possessHoldTimer / HoldToPossessDuration) : 0f;

    private void Awake() => Instance = this;

    public void AddSouls(int amount)
    {
        if (amount == 0) return;
        Souls = Mathf.Max(0, Souls + amount);
        OnSoulsChanged?.Invoke(Souls);
    }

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

        if (IsGhost)
        {
            UpdateLookedHost();
            UpdatePossessHold(useHeld);
        }
        else if (Keyboard.current.gKey.wasPressedThisFrame
                 && !Player.ExamineController.IsExamining)
        {
            Release();
        }
    }

    private void UpdatePossessHold(bool useHeld)
    {
        bool validTarget = lookedHost != null && lookedHost.CanBePossessed && HasEnoughSoulsFor(lookedHost);

        if (!useHeld || !validTarget)
        {
            if (holdTarget != null) GameManager.Instance.ShowInteractProgress(false, 0f);
            holdTarget = null;
            possessHoldTimer = 0f;
            return;
        }

        if (holdTarget != lookedHost)
        {
            holdTarget = lookedHost;
            possessHoldTimer = 0f;
        }

        possessHoldTimer += Time.deltaTime;
        GameManager.Instance.ShowInteractProgress(true, PossessHoldProgress);

        if (possessHoldTimer >= HoldToPossessDuration)
        {
            var target = holdTarget;
            holdTarget = null;
            possessHoldTimer = 0f;
            GameManager.Instance.ShowInteractProgress(false, 0f);
            Possess(target);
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

        var panel = GameManager.Instance.InteractInfoPanel;

        if (found == null)
        {
            if (lookedHost != null) panel.HideInfo();
            lookedHost = null;
            return;
        }

        lookedHost = found;

        bool canAfford = HasEnoughSoulsFor(lookedHost);
        string soulsLabel = canAfford
            ? $"(Hồn: {Souls}/{lookedHost.SoulCost})"
            : $"(Hồn: <color=#FF4444>{Souls}/{lookedHost.SoulCost}</color>)";

        string promptText;
        if (lookedHost.IsExhausted)
            promptText = lookedHost.ExhaustedPrompt;
        else if (!canAfford)
            promptText = $"Không đủ hồn để nhập {soulsLabel}";
        else
            promptText = $"{PossessPrompt} {soulsLabel}";

        InteractContext use = new()
        {
            InputAction = Player.InteractController.UseAction,
            InteractName = promptText
        };
        panel.ShowInfo(new()
        {
            ObjectName = lookedHost.DisplayName,
            Contexts = new[] { use }
        });
    }

    public void Possess(PossessableHost host)
    {
        if (host == null || !host.CanBePossessed || !HasEnoughSoulsFor(host)) return;

        Souls -= host.SoulCost;
        OnSoulsChanged?.Invoke(Souls);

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

        if (possessionTimerRoutine != null) StopCoroutine(possessionTimerRoutine);
        if (host.PossessionTimeLimit > 0f)
        {
            possessionEndTime = Time.time + host.PossessionTimeLimit;
            possessionTimerRoutine = StartCoroutine(AutoReleaseAfter(host.PossessionTimeLimit));
        }
        else
        {
            possessionEndTime = -1f;
        }
    }

    private IEnumerator AutoReleaseAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (!IsGhost) Release();
    }

    /// <summary>
    /// Gọi hàm này từ hệ thống nhiệm vụ (ObjectiveManager, Quest...) khi một
    /// nhiệm vụ/mục tiêu được hoàn thành. Nếu người chơi đang nhập hồn, sẽ tự
    /// động xuất hồn ra ngay. Nếu đang ở dạng hồn thì không làm gì cả.
    /// </summary>
    public void OnObjectiveCompleted()
    {
        if (!IsGhost) Release();
    }

    public void Release()
    {
        if (Current == null) return;
        var host = Current;
        Current = null;

        if (possessionTimerRoutine != null)
        {
            StopCoroutine(possessionTimerRoutine);
            possessionTimerRoutine = null;
        }
        possessionEndTime = -1f;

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
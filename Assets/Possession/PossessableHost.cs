using UnityEngine;
using UnityEngine.AI;
using UHFPS.Runtime;

public class PossessableHost : MonoBehaviour
{
    [Header("Identity")]
    public string HostID = "father";
    public string DisplayName = "Người cha";
    public bool Unlocked = true;

    [Header("Giới hạn nhập hồn")]
    [Tooltip("Số hồn cần để nhập vào NPC.")]
    public int SoulCost = 1;
    [Tooltip("Số lần có thể nhập vào NPC. Để -1 nếu không giới hạn.")]
    public int MaxPossessions = -1;
    [Tooltip("Thông báo khi NPC hết lượt nhập.")]
    public string ExhaustedPrompt = "Đã hết lượt nhập hồn";
    [Tooltip("Thời gian trong NPC này mỗi lượt nhập. Để 0 nếu không giới hạn.")]
    public float PossessionTimeLimit = 0f;

    public int PossessionsRemaining { get; private set; } = -1;
    public bool IsExhausted => MaxPossessions >= 0 && PossessionsRemaining <= 0;

    public bool CanBePossessed => Unlocked && !IsExhausted;

    [Header("Profile khi bị nhập")]
    public float WalkSpeed = 3f;
    public float RunSpeed = 6f;
    public float CrouchSpeed = 2f;
    public float JumpHeight = 1f;
    public bool CanRun = true;
    public bool CanJump = true;
    public bool CanCrouch = true;
    public PlayerStateMachine.ControllerState Standing;
    public PlayerStateMachine.ControllerState Crouching;

    [Header("Đôi tay")]
    public Material[] HandsMaterials;

    [Header("Tắt khi bị nhập")]
    public NavMeshAgent Agent;
    public Animator Animator;
    public Behaviour[] AIBehaviours;
    public Renderer[] BodyRenderers;
    public Collider[] BodyColliders;

    [Header("Xuất hồn")]
    public float NavMeshSearchRadius = 3f;

    public bool IsPossessed { get; private set; }

    private void Awake()
    {
        PossessionsRemaining = MaxPossessions;
    }

    public void OnPossessed()
    {
        IsPossessed = true;
        if (Agent) Agent.enabled = false;
        if (Animator) Animator.enabled = false;

        foreach (var b in AIBehaviours) b.enabled = false;
        foreach (var c in BodyColliders) c.enabled = false;
        foreach (var r in BodyRenderers) r.enabled = false;

        if (MaxPossessions >= 0)
        {
            PossessionsRemaining = Mathf.Max(0, PossessionsRemaining - 1);
            if (IsExhausted) Unlocked = false;
        }
    }

    public void OnReleased(Vector3 position, Quaternion rotation)
    {
        IsPossessed = false;

        bool onNavMesh = false;
        if (Agent)
        {
            if (NavMesh.SamplePosition(position, out var hit, NavMeshSearchRadius, NavMesh.AllAreas))
            {
                position = hit.position;
                onNavMesh = true;
            }
            else
            {
                Debug.LogWarning($"[{name}] Không tìm thấy NavMesh gần vị trí xuất hồn, NavMeshAgent sẽ giữ trạng thái tắt.");
            }
        }

        transform.SetPositionAndRotation(position, rotation);

        foreach (var r in BodyRenderers) r.enabled = true;
        foreach (var c in BodyColliders) c.enabled = true;
        if (Animator) Animator.enabled = true;

        if (Agent && onNavMesh)
        {
            Agent.enabled = true;
            Agent.Warp(position);
        }

        foreach (var b in AIBehaviours) b.enabled = true;
    }
}
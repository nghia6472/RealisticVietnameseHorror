using UnityEngine;
using UnityEngine.AI;
using UHFPS.Runtime;

public class PossessableHost : MonoBehaviour
{
    [Header("Identity")]
    public string HostID = "father";
    public string DisplayName = "Người cha";  
    public bool Unlocked = true; 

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

    public bool IsPossessed { get; private set; }

    public void OnPossessed()
    {
        IsPossessed = true;
        if (Agent) Agent.enabled = false;
        if (Animator) Animator.enabled = false;
        
        foreach (var b in AIBehaviours) b.enabled = false;
        foreach (var c in BodyColliders) c.enabled = false;
        foreach (var r in BodyRenderers)
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
    }

    public void OnReleased(Vector3 position, Quaternion rotation)
    {
        IsPossessed = false;
        transform.SetPositionAndRotation(position, rotation);
        
        foreach (var r in BodyRenderers)
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (var c in BodyColliders) c.enabled = true;
        foreach (var b in AIBehaviours) b.enabled = true;
        
        if (Animator) Animator.enabled = true;
        if (Agent) { Agent.enabled = true; Agent.Warp(position); }
    }
}
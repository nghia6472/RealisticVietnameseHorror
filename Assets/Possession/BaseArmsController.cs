using UnityEngine;
using UHFPS.Runtime;

/// <summary>
/// Bộ tay "nền" luôn hiển thị suốt gameplay (kể cả dạng hồn, kể cả không cầm gì).
/// - Tay phải: chỉ hiện khi KHÔNG cầm vật phẩm nào; khi cầm item thì tay phải do
///   chính item (CameraItem, LighterItem...) đảm nhiệm nên tay phải của bộ nền bị ẩn.
/// - Tay trái: luôn hiện, TRỪ KHI item đang cầm tự vẽ tay trái của nó (camera, súng,
///   rìu...) - lúc đó tay trái nền cũng bị ẩn để không bị trùng 2 tay trái.
///   Khai báo các item đó trong "Items Hiding Left Arm".
///
/// Gắn script này vào object gốc của bộ tay nền (đặt dưới HandsHolder, cùng cấp với
/// các item) KHÔNG thêm object này vào danh sách PlayerItems của PlayerItemsManager.
/// </summary>
public class BaseArmsController : MonoBehaviour
{
    [Header("Animator")]
    [Tooltip("Animator của bộ tay nền. Chỉ cần 1 state idle (tư thế 2 tay + thở nhẹ) vì lắc tay khi chạy do HandsHolder/camera xử lý.")]
    public Animator animator;
    [Tooltip("Bật nếu Animator có float parameter để blend idle/đi/chạy. Mặc định tắt: controller của các item UHFPS không có walk/run.")]
    public bool driveSpeedParam = false;
    [Tooltip("Tên float parameter: 0 = đứng yên, ~0.5 = đi bộ, 1 = chạy.")]
    public string speedParam = "Speed";
    [Tooltip("Tốc độ làm mượt giá trị Speed.")]
    public float speedDamping = 10f;

    [Header("Tay phải (ẩn khi đang cầm item)")]
    [Tooltip("Renderer của riêng tay phải, nếu tay phải là mesh tách rời.")]
    public Renderer[] rightArmRenderers;
    [Tooltip("Dùng khi 2 tay chung 1 mesh: bone tay phải (vai/cánh tay trên) sẽ bị scale về 0 để ẩn. Để trống thì tự tìm 'upper_arm.R'.")]
    public Transform[] rightArmBones;

    [Header("Tay trái (ẩn khi item tự vẽ tay trái)")]
    [Tooltip("Bone tay trái bị scale về 0 để ẩn. Để trống thì tự tìm 'upper_arm.L'.")]
    public Transform[] leftArmBones;
    [Tooltip("Tên các item mà bản thân item đã vẽ tay trái (ví dụ Camera, Pistol, Axe). Khi cầm các item này, tay trái nền sẽ ẩn. So khớp theo tên item hoặc tên GameObject, không phân biệt hoa thường, chỉ cần chứa chuỗi.")]
    public string[] itemsHidingLeftArm;
    [Tooltip("Bật để ẩn tay trái nền với MỌI item (dùng khi tất cả item đều tự vẽ tay trái).")]
    public bool hideLeftArmForAllItems = false;
    [Tooltip("Bật để in tên item đang cầm ra Console (dùng để biết tên điền vào 'Items Hiding Left Arm'). Tắt khi xong.")]
    public bool debugLogItemName = false;

    private PlayerManager Player => PlayerManager.Instance;

    private CharacterController characterController;
    private float currentSpeed;
    private Vector3[] baseRightScales;
    private Vector3[] baseLeftScales;
    private PlayerItemBehaviour lastLoggedItem;

    private void Awake()
    {
        // Trong rig này bone bàn tay (hand.R/hand.L cùng các ngón) KHÔNG nằm dưới
        // upper_arm, nên ẩn tay phải phải ẩn cả upper_arm.R lẫn hand.R.
        rightArmBones = EnsureBones(rightArmBones, "upper_arm.R", "hand.R");
        leftArmBones = EnsureBones(leftArmBones, "upper_arm.L", "hand.L");
    }

    /// <summary>Bổ sung các bone còn thiếu (tìm theo tên) vào danh sách, không trùng lặp.</summary>
    private Transform[] EnsureBones(Transform[] current, params string[] boneNames)
    {
        var list = new System.Collections.Generic.List<Transform>();
        if (current != null)
        {
            foreach (Transform t in current)
            {
                if (t != null) list.Add(t);
            }
        }

        Transform[] all = GetComponentsInChildren<Transform>(true);
        foreach (string boneName in boneNames)
        {
            foreach (Transform t in all)
            {
                if (t.name == boneName)
                {
                    if (!list.Contains(t)) list.Add(t);
                    break;
                }
            }
        }

        return list.ToArray();
    }

    private void LateUpdate()
    {
        if (Player == null) return;

        UpdateAnimator();
        UpdateArms();
    }

    private void UpdateAnimator()
    {
        if (!driveSpeedParam || animator == null || string.IsNullOrEmpty(speedParam)) return;

        if (characterController == null)
            characterController = Player.GetComponent<CharacterController>();

        float target = 0f;
        if (characterController != null)
        {
            Vector3 v = characterController.velocity;
            v.y = 0f;

            float runSpeed = Player.PlayerStateMachine.PlayerBasicSettings.RunSpeed;
            if (runSpeed > 0.01f)
                target = Mathf.Clamp01(v.magnitude / runSpeed);
        }

        currentSpeed = Mathf.Lerp(currentSpeed, target, Time.deltaTime * speedDamping);
        animator.SetFloat(speedParam, currentSpeed);
    }

    private void UpdateArms()
    {
        // IsAnyEquipped = currentItem != null: ẩn ngay khi bắt đầu chọn item, hiện lại
        // sau khi item đã hạ xuống xong (currentItem về null).
        bool itemHeld = Player.PlayerItems != null && Player.PlayerItems.IsAnyEquipped;

        bool rightVisible = !itemHeld;
        bool leftVisible = !(itemHeld && CurrentItemHidesLeftArm());

        if (rightArmRenderers != null)
        {
            foreach (var r in rightArmRenderers)
            {
                if (r != null) r.enabled = rightVisible;
            }
        }

        // Chạy trong LateUpdate (sau Animator) để scale ghi đè lên pose của animation.
        ApplyBoneVisibility(rightArmBones, ref baseRightScales, rightVisible);
        ApplyBoneVisibility(leftArmBones, ref baseLeftScales, leftVisible);
    }

    private bool CurrentItemHidesLeftArm()
    {
        PlayerItemBehaviour item = Player.PlayerItems.CurrentItem;
        if (item == null) return false;

        if (debugLogItemName && item != lastLoggedItem)
        {
            lastLoggedItem = item;
            Debug.Log($"[BaseArms] Đang cầm item: Name='{item.Name}', GameObject='{item.name}'", item);
        }

        if (hideLeftArmForAllItems) return true;
        if (itemsHidingLeftArm == null) return false;

        foreach (string key in itemsHidingLeftArm)
        {
            if (string.IsNullOrWhiteSpace(key)) continue;
            if (Contains(item.Name, key) || Contains(item.name, key))
                return true;
        }

        return false;
    }

    private static bool Contains(string source, string key)
    {
        return !string.IsNullOrEmpty(source) &&
               source.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void ApplyBoneVisibility(Transform[] bones, ref Vector3[] baseScales, bool visible)
    {
        if (bones == null) return;

        if (baseScales == null || baseScales.Length != bones.Length)
        {
            baseScales = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                baseScales[i] = bones[i] != null ? bones[i].localScale : Vector3.one;
        }

        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            bones[i].localScale = visible ? baseScales[i] : Vector3.zero;
        }
    }
}
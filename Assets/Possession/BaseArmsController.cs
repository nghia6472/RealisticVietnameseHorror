using UnityEngine;
using UHFPS.Runtime;

/// <summary>
/// Bộ tay "nền" luôn hiển thị suốt gameplay (kể cả dạng hồn, kể cả không cầm gì).
/// - Tay trái: luôn hiện, lắc theo tốc độ di chuyển (idle / đi / chạy) qua Animator.
/// - Tay phải: chỉ hiện khi KHÔNG cầm vật phẩm nào; khi cầm item thì tay phải do
///   chính item (CameraItem, LighterItem...) đảm nhiệm nên tay phải của bộ nền bị ẩn.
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
    [Tooltip("Dùng khi 2 tay chung 1 mesh: bone tay phải (vai/cánh tay trên) sẽ bị scale về 0 để ẩn.")]
    public Transform[] rightArmBones;

    private PlayerManager Player => PlayerManager.Instance;

    private CharacterController characterController;
    private float currentSpeed;
    private bool rightArmVisible = true;
    private Vector3[] baseBoneScales;

    private void LateUpdate()
    {
        if (Player == null) return;

        UpdateAnimator();
        UpdateRightArm();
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

    private void UpdateRightArm()
    {
        // IsAnyEquipped = currentItem != null: ẩn ngay khi bắt đầu chọn item, hiện lại
        // sau khi item đã hạ xuống xong (currentItem về null).
        bool itemHeld = Player.PlayerItems != null && Player.PlayerItems.IsAnyEquipped;
        rightArmVisible = !itemHeld;

        if (rightArmRenderers != null)
        {
            foreach (var r in rightArmRenderers)
            {
                if (r != null) r.enabled = rightArmVisible;
            }
        }

        // Chạy trong LateUpdate (sau Animator) để scale ghi đè lên pose của animation.
        if (rightArmBones != null)
        {
            if (baseBoneScales == null || baseBoneScales.Length != rightArmBones.Length)
            {
                baseBoneScales = new Vector3[rightArmBones.Length];
                for (int i = 0; i < rightArmBones.Length; i++)
                    baseBoneScales[i] = rightArmBones[i] != null ? rightArmBones[i].localScale : Vector3.one;
            }

            for (int i = 0; i < rightArmBones.Length; i++)
            {
                if (rightArmBones[i] == null) continue;
                rightArmBones[i].localScale = rightArmVisible ? baseBoneScales[i] : Vector3.zero;
            }
        }
    }
}
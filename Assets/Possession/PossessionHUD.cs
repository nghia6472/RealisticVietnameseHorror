using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// HUD hiển thị số hồn hiện có của người chơi và thời gian còn lại trước khi
/// tự động xuất hồn khi đang ở trong xác NPC. Gắn script này vào 1 object UI
/// (dưới Canvas) rồi kéo thả các Text/GameObject tương ứng vào Inspector.
/// </summary>
public class PossessionHUD : MonoBehaviour
{
    [Header("Hồn (Souls)")]
    [Tooltip("Icon hồn hiển thị cạnh số lượng (tùy chọn, chỉ để tham khảo, script không chỉnh gì trên icon này).")]
    public Image soulsIcon;
    [Tooltip("Text hiển thị số hồn hiện có, đặt cạnh icon.")]
    public TMP_Text soulsText;
    [Tooltip("Định dạng chuỗi hiển thị, {0} sẽ được thay bằng số hồn. Chỉ còn số vì đã có icon đại diện cho \"hồn\".")]
    public string soulsFormat = "{0}";

    [Header("Thời gian nhập hồn")]
    [Tooltip("Object chứa thanh/đồng hồ đếm ngược - sẽ tự ẩn khi đang ở dạng hồn hoặc NPC không giới hạn thời gian.")]
    public GameObject timerContainer;
    [Tooltip("Text hiển thị thời gian còn lại.")]
    public TMP_Text timerText;
    [Tooltip("Định dạng {0} = phút, {1} = giây.")]
    public string timerFormat = "{0:00}:{1:00}";

    [Header("Thông báo bị từ chối (thiếu hồn / hết lượt)")]
    [Tooltip("Thời gian (giây) thông báo hiển thị trên TimerContainer.")]
    public float rejectMessageDuration = 1.5f;
    [Tooltip("Thời gian (giây) hiệu ứng rung.")]
    public float shakeDuration = 0.35f;
    [Tooltip("Biên độ rung (pixel).")]
    public float shakeMagnitude = 12f;
    [Tooltip("Màu chữ khi hiển thị thông báo bị từ chối.")]
    public Color rejectColor = new Color(1f, 0.27f, 0.27f, 1f);

    private PossessionManager subscribedManager;
    private float rejectTimer;
    private Coroutine shakeRoutine;
    private Color timerDefaultColor = Color.white;
    private bool hasDefaultColor;
    private Vector2 containerBasePos;
    private bool isShaking;

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void OnDisable()
    {
        if (subscribedManager != null)
        {
            subscribedManager.OnSoulsChanged -= HandleSoulsChanged;
            subscribedManager.OnPossessRejected -= HandlePossessRejected;
            subscribedManager = null;
        }

        StopShake();
        rejectTimer = 0f;
        if (timerText != null && hasDefaultColor) timerText.color = timerDefaultColor;
    }

    /// <summary>
    /// PossessionManager.Instance có thể chưa sẵn sàng ở OnEnable (thứ tự Awake),
    /// nên thử đăng ký lại trong Update cho tới khi thành công.
    /// </summary>
    private void TrySubscribe()
    {
        if (subscribedManager != null) return;
        var pm = PossessionManager.Instance;
        if (pm == null) return;

        subscribedManager = pm;
        pm.OnSoulsChanged += HandleSoulsChanged;
        pm.OnPossessRejected += HandlePossessRejected;
        HandleSoulsChanged(pm.Souls);
    }

    private void HandleSoulsChanged(int souls)
    {
        if (soulsText != null) soulsText.text = string.Format(soulsFormat, souls);
    }

    private void HandlePossessRejected(string message)
    {
        if (timerContainer == null) return;

        if (timerText != null)
        {
            if (!hasDefaultColor) { timerDefaultColor = timerText.color; hasDefaultColor = true; }
            timerText.text = message;
            timerText.color = rejectColor;
        }

        rejectTimer = rejectMessageDuration;
        timerContainer.SetActive(true);

        StopShake();
        shakeRoutine = StartCoroutine(ShakeRoutine());
    }

    private System.Collections.IEnumerator ShakeRoutine()
    {
        var rt = timerContainer.transform as RectTransform;
        if (rt == null) yield break;

        isShaking = true;
        containerBasePos = rt.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < shakeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float falloff = 1f - Mathf.Clamp01(elapsed / shakeDuration);
            float offsetX = Mathf.Sin(elapsed * 90f) * shakeMagnitude * falloff;
            rt.anchoredPosition = containerBasePos + new Vector2(offsetX, 0f);
            yield return null;
        }

        rt.anchoredPosition = containerBasePos;
        isShaking = false;
        shakeRoutine = null;
    }

    private void StopShake()
    {
        if (shakeRoutine != null)
        {
            StopCoroutine(shakeRoutine);
            shakeRoutine = null;
        }

        if (isShaking && timerContainer != null && timerContainer.transform is RectTransform rt)
            rt.anchoredPosition = containerBasePos;

        isShaking = false;
    }

    private void Update()
    {
        TrySubscribe();

        var pm = PossessionManager.Instance;
        if (pm == null) return;

        // Đang hiển thị thông báo bị từ chối: giữ container hiện, bỏ qua đồng hồ đếm ngược.
        if (rejectTimer > 0f)
        {
            rejectTimer -= Time.unscaledDeltaTime;
            if (timerContainer != null) timerContainer.SetActive(true);

            if (rejectTimer <= 0f)
            {
                rejectTimer = 0f;
                if (timerText != null && hasDefaultColor) timerText.color = timerDefaultColor;
            }
            return;
        }

        float remaining = pm.PossessionTimeRemaining;
        bool show = remaining >= 0f;

        if (timerContainer != null) timerContainer.SetActive(show);

        if (show && timerText != null)
        {
            int totalSeconds = Mathf.CeilToInt(remaining);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = string.Format(timerFormat, minutes, seconds);
        }
    }
}
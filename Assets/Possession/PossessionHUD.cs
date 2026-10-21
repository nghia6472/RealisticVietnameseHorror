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
    [Header("Hồn")]
    [Tooltip("Icon hồn.")]
    public Image soulsIcon;
    [Tooltip("Text số hồn.")]
    public TMP_Text soulsText;
    public string soulsFormat = "{0}";

    [Header("Thời gian nhập hồn")]
    public GameObject timerContainer;
    [Tooltip("Text hiển thị thời gian còn lại.")]
    public TMP_Text timerText;
    [Tooltip("Định dạng {0} = phút, {1} = giây.")]
    public string timerFormat = "{0:00}:{1:00}";

    private void OnEnable()
    {
        if (PossessionManager.Instance != null)
        {
            PossessionManager.Instance.OnSoulsChanged += HandleSoulsChanged;
            HandleSoulsChanged(PossessionManager.Instance.Souls);
        }
    }

    private void OnDisable()
    {
        if (PossessionManager.Instance != null)
            PossessionManager.Instance.OnSoulsChanged -= HandleSoulsChanged;
    }

    private void HandleSoulsChanged(int souls)
    {
        if (soulsText != null) soulsText.text = string.Format(soulsFormat, souls);
    }

    private void Update()
    {
        var pm = PossessionManager.Instance;
        if (pm == null) return;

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
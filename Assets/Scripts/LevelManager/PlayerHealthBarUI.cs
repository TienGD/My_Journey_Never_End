using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiển thị thanh máu theo từng ô sprite Heal lồng trong khung BoỏrderHeal:
/// - Chỉ hiển thị sau khi Player bấm Space bắt đầu chạy (IsRunBegun == true).
/// - Tự động đồng bộ số ô máu tương ứng với PlayerHealth.CurrentHealth / MaxHealth.
/// </summary>
public class PlayerHealthBarUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject rootContainer;
    [SerializeField] private List<Image> healSegments = new List<Image>();

    private PlayerHealth boundHealth;
    private bool isVisible;

    private void Awake()
    {
        if (rootContainer == null)
        {
            rootContainer = gameObject;
        }
    }

    private void OnEnable()
    {
        TryBindPlayerHealth();
        RefreshVisibility();
    }

    private void OnDisable()
    {
        UnbindPlayerHealth();
    }

    private void Update()
    {
        if (boundHealth == null)
        {
            TryBindPlayerHealth();
        }

        RefreshVisibility();
    }

    public void SetVisible(bool visible)
    {
        isVisible = visible;
        if (rootContainer != null && rootContainer.activeSelf != visible)
        {
            rootContainer.SetActive(visible);
        }
    }

    public void RefreshVisibility()
    {
        Player player = Player.Instance;
        bool shouldShow = player != null
            && player.IsRunBegun
            && !player.IsDead
            && (GameUIManager.Instance == null || !GameUIManager.Instance.IsBlockingRunInput);

        if (isVisible != shouldShow || (rootContainer != null && rootContainer.activeSelf != shouldShow))
        {
            SetVisible(shouldShow);
        }
    }

    private void TryBindPlayerHealth()
    {
        Player player = Player.Instance != null ? Player.Instance : FindAnyObjectByType<Player>();
        if (player == null || player.Health == null) return;

        if (boundHealth == player.Health) return;

        UnbindPlayerHealth();
        boundHealth = player.Health;
        boundHealth.HealthChanged += HandleHealthChanged;
        HandleHealthChanged(boundHealth.CurrentHealth, boundHealth.MaxHealth);
    }

    private void UnbindPlayerHealth()
    {
        if (boundHealth != null)
        {
            boundHealth.HealthChanged -= HandleHealthChanged;
            boundHealth = null;
        }
    }

    private void HandleHealthChanged(int currentHealth, int maxHealth)
    {
        EnsureSegmentCount(maxHealth);

        for (int i = 0; i < healSegments.Count; i++)
        {
            Image seg = healSegments[i];
            if (seg == null) continue;

            bool withinMax = i < maxHealth;
            seg.gameObject.SetActive(withinMax);
            if (withinMax)
            {
                seg.enabled = i < currentHealth;
            }
        }
    }

    private void EnsureSegmentCount(int maxHealth)
    {
        if (maxHealth <= healSegments.Count || healSegments.Count == 0) return;

        Image template = healSegments[healSegments.Count - 1];
        if (template == null) return;

        float stepX = healSegments.Count >= 2 && healSegments[1] != null && healSegments[0] != null
            ? healSegments[1].rectTransform.anchoredPosition.x - healSegments[0].rectTransform.anchoredPosition.x
            : 64f;

        while (healSegments.Count < maxHealth)
        {
            Image clone = Instantiate(template, template.transform.parent);
            clone.name = $"HealSlot_{healSegments.Count}";
            Vector2 pos = healSegments[healSegments.Count - 1].rectTransform.anchoredPosition;
            clone.rectTransform.anchoredPosition = new Vector2(pos.x + stepX, pos.y);
            healSegments.Add(clone);
        }
    }
}

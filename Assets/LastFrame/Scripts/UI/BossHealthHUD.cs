
using System.Collections;
using System.Collections.Generic;
using LastFrame.Enemies;
using TMPro;
using UnityEngine;

namespace LastFrame.UI
{
    public class BossHealthHUD : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject bossPanel;
        [SerializeField] private RectTransform healthContainer;
        [SerializeField] private GameObject segmentTemplate;
        [SerializeField] private TMP_Text phaseLabel;

        [Header("Animation")]
        [SerializeField] private float drainSpeed = 4f;
        [SerializeField] private float hideDelay = 1.2f;

        private BossReplacement boss;
        private readonly List<Transform> fills = new();

        private int currentHealth;

        private void Start()
        {

            boss = FindFirstObjectByType<BossReplacement>();

            if (boss == null)
            {
                bossPanel.SetActive(false);
                return;
            }

            BuildSegments(boss.MaxHealth);

            currentHealth = boss.Health;

            boss.OnHealthChanged += HandleHealth;
            boss.OnPhaseChanged += HandlePhase;
            boss.OnDefeated += HandleDefeated;

            HandlePhase(boss.PhaseIndex);

            for (int i = 0; i < fills.Count; i++)
            {
                fills[i].localScale = new Vector3(
                    i < currentHealth ? 1f : 0f,
                    1f,
                    1f
                );
            }

            bossPanel.SetActive(true);
        }

        private void BuildSegments(int maxHealth)
        {
            segmentTemplate.SetActive(false);

            for (int i = 0; i < maxHealth; i++)
            {
                GameObject segment = Instantiate(
                    segmentTemplate,
                    healthContainer
                );

                segment.name = $"HealthSegment_{i + 1}";

                RectTransform fill = segment
                    .transform.Find("Fill")
                    .GetComponent<RectTransform>();

                fill.pivot = new Vector2(0f, 0.5f);

                fills.Add(fill);

                segment.SetActive(true);
            }
        }

        private void Update()
        {
            for (int i = 0; i < fills.Count; i++)
            {
                float target = i < currentHealth ? 1f : 0f;

                float shown = Mathf.MoveTowards(
                    fills[i].localScale.x,
                    target,
                    drainSpeed * Time.deltaTime
                );

                fills[i].localScale = new Vector3(
                    shown, 1f, 1f
                );
            }
        }

        /// <summary>05/12: hides the bar until the boss shows up (BossEntrance).</summary>
        public void SetVisible(bool on)
        {
            if (bossPanel && boss != null && !boss.IsDefeated) bossPanel.SetActive(on);
        }

        private void HandleHealth(int current, int max)
        {
            currentHealth = current;
        }

        private void HandlePhase(int index)
        {
            phaseLabel.text = boss.PhaseName.ToUpperInvariant();
        }

        private void HandleDefeated()
        {
            currentHealth = 0;
            phaseLabel.text = "DERROTADO";

            StartCoroutine(HideAfterDefeat());
        }

        private IEnumerator HideAfterDefeat()
        {
            yield return new WaitForSeconds(hideDelay);

            bossPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (boss == null) return;

            boss.OnHealthChanged -= HandleHealth;
            boss.OnPhaseChanged -= HandlePhase;
            boss.OnDefeated -= HandleDefeated;
        }
    }
}

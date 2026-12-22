using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// S8: potvrdenka po VIP návšteve. Odmeny už pripísal a uložil VipGuestController, okno ich len ukáže.
public sealed class S8VipFigmaPanel : MonoBehaviour
{
    [Serializable]
    private sealed class RequestRow
    {
        public GameObject root;
        public Image icon;
        public TMP_Text nameText;
        public Image stateIcon;
    }

    private const int MaxStars = 5;

    private static readonly Color ServedColor = new Color32(0x45, 0x1A, 0x03, 0xFF);
    private static readonly Color MissedColor = new Color32(0x6B, 0x4A, 0x2E, 0xFF);

    [Header("Hosť")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text guestNameText;
    [SerializeField] private TMP_Text requestsServedText;
    [SerializeField] private StarRow stars;

    [Header("Požiadavky")]
    [SerializeField] private RequestRow[] requestRows;
    [SerializeField] private NeedIconSet needIcons;
    [SerializeField] private Sprite servedIcon;
    [SerializeField] private Sprite missedIcon;

    [Header("Odmeny")]
    [SerializeField] private RewardRow[] rewardRows;
    [SerializeField] private GameObject perfectTag;

    [SerializeField] private Button claimButton;

    // Bežné okno S4 aj s nevyzdvihnutou odmenou počká, kým je S8 otvorené.
    private readonly List<GameObject> temporarilyHiddenS4 = new();
    private float nextS4VisibilityCheck;

    private void Awake()
    {
        if (claimButton != null)
            claimButton.onClick.AddListener(Close);
    }

    private void OnDestroy() => RestoreOrdinaryWaveResults();

    public static bool TryShowCompleted(
        VipGuestDefinition guest, VipVisitSave visit, int rating, List<VipReward> grantedRewards)
    {
        if (guest == null || visit == null || grantedRewards == null)
            return false;

        var prefab = Resources.Load<S8VipFigmaPanel>("S8VipFigmaPanel");
        if (prefab == null)
        {
            Debug.LogError("S8: Resources/S8VipFigmaPanel.prefab is missing.");
            return false;
        }

        var panel = Instantiate(prefab);
        panel.Display(guest, visit, rating, grantedRewards);
        panel.HideOrdinaryWaveResults();
        return true;
    }

    private void Display(VipGuestDefinition guest, VipVisitSave visit, int rating, List<VipReward> grantedRewards)
    {
        portraitImage.sprite = guest.portrait;
        guestNameText.text = GameText.Guest(guest.displayName);

        int total = guest.requirements.Count;
        int served = 0;

        for (int i = 0; i < requestRows.Length; i++)
        {
            var row = requestRows[i];
            row.root.SetActive(i < total);
            if (i >= total) continue;

            var request = guest.requirements[i];
            bool done = visit.completed != null && visit.completed.Contains(request.id);
            if (done) served++;

            row.icon.sprite = needIcons.For(request);
            row.nameText.text = GameText.Request(request);
            row.nameText.color = done ? ServedColor : MissedColor;
            row.stateIcon.sprite = done ? servedIcon : missedIcon;
        }

        requestsServedText.text = GameText.Get("s8_requests_of", "{0} of {1} requests served", served, total);

        foreach (var row in rewardRows)
        {
            int amount = 0;
            foreach (var reward in grantedRewards)
                if (reward.resource == row.resource)
                    amount += reward.amount;

            row.Show(amount);
        }

        perfectTag.SetActive(served == total && rating == MaxStars);
        stars.Show(rating);
    }

    private void Close()
    {
        claimButton.interactable = false;
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        // Výsledok vlny sa môže otvoriť aj potom, čo je S8 na obrazovke.
        if (Time.unscaledTime < nextS4VisibilityCheck)
            return;

        nextS4VisibilityCheck = Time.unscaledTime + 0.1f;
        HideOrdinaryWaveResults();
    }

    private void HideOrdinaryWaveResults()
    {
        foreach (var result in FindObjectsByType<S4FigmaResultsUI>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!result.gameObject.activeInHierarchy)
                continue;

            if (!temporarilyHiddenS4.Contains(result.gameObject))
                temporarilyHiddenS4.Add(result.gameObject);

            // HideResults() by zmenilo stav S4, vypnutie okna odmenu nevyplatí ani nezahodí.
            result.gameObject.SetActive(false);
        }
    }

    private void RestoreOrdinaryWaveResults()
    {
        foreach (var window in temporarilyHiddenS4)
            if (window != null)
                window.SetActive(true);

        temporarilyHiddenS4.Clear();
    }
}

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

    private static S8VipFigmaPanel shown;
    public static bool IsShowing => shown != null && shown.isActiveAndEnabled;

    private void Awake()
    {
        shown = this;
        if (claimButton != null)
            claimButton.onClick.AddListener(Close);
    }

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

        bool perfect = rating == MaxStars;
        perfectTag.SetActive(perfect);
        if (perfect)
        {
            var burst = new GameObject("Perfect Stay Confetti", typeof(RectTransform), typeof(CanvasRenderer));
            burst.transform.SetParent(perfectTag.transform, false);
            burst.AddComponent<PerfectStayConfetti>().raycastTarget = false;
        }
        stars.Show(rating);
    }

    private void Close()
    {
        claimButton.interactable = false;
        Destroy(gameObject);
    }
}

// One short-lived UI mesh, independent of game time and gameplay randomness.
internal sealed class PerfectStayConfetti : Graphic
{
    private float elapsed;

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= 1.4f) Destroy(gameObject);
        else SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int i = 0; i < 32; i++)
        {
            float t = elapsed - (i % 4) * .035f;
            if (t <= 0f) continue;
            float side = i % 2 == 0 ? 1f : -1f;
            var center = new Vector2(side * (90f + (70f + i * 6f) * t),
                (180f + i * 37f % 190f) * t - 360f * t * t);
            float angle = i + side * t * 9f;
            var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var x = axis * 8f;
            var y = Vector2.Perpendicular(axis) * (4f * Mathf.Abs(Mathf.Cos(i + t * 7f)));
            Color tint = Color.HSVToRGB(i * .31f % 1f, .65f, 1f);
            tint.a = Mathf.Clamp01((1.28f - t) * 3f);
            int start = mesh.currentVertCount;
            mesh.AddVert(center - x - y, tint, Vector2.zero);
            mesh.AddVert(center - x + y, tint, Vector2.zero);
            mesh.AddVert(center + x + y, tint, Vector2.zero);
            mesh.AddVert(center + x - y, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}

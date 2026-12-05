using UnityEngine;

public class MoveWorkerCentering : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private RectTransform menuPanel;
    [SerializeField] private RectTransform moveWorkerButton;
    [SerializeField] private GameObject upgradeButton;

    private Vector2 originalPosition;
    private bool isCentered;

    public void Refresh(bool isWaveRunning)
    {
        if (menuPanel == null ||
            moveWorkerButton == null ||
            upgradeButton == null)
            return;

        if (isWaveRunning)
        {
            if (!isCentered)
            {
                originalPosition =
                    moveWorkerButton.anchoredPosition;

                isCentered = true;
            }

            Vector3 menuCenter = menuPanel.TransformPoint(
                menuPanel.rect.center);

            Vector3 buttonCenter = moveWorkerButton.TransformPoint(
                moveWorkerButton.rect.center);

            Transform parent = moveWorkerButton.parent;

            float offset = parent.InverseTransformPoint(menuCenter).x
                         - parent.InverseTransformPoint(buttonCenter).x;

            moveWorkerButton.anchoredPosition +=
                new Vector2(offset, 0f);
        }
        else
        {
            RestorePosition();
        }
    }

    private void OnDisable()
    {
        RestorePosition();
    }

    private void RestorePosition()
    {
        if (!isCentered || moveWorkerButton == null)
            return;

        moveWorkerButton.anchoredPosition = originalPosition;
        isCentered = false;
    }
}

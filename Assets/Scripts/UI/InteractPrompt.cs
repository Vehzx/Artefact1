using TMPro;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class InteractPrompt : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI text;
    [SerializeField] private PlayerInteractor interactor;

    private CanvasGroup canvasGroup;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        // must never block the mouse
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        // hidden with alpha rather than SetActive, so it keeps listening while hidden
        canvasGroup.alpha = 0f;
    }

    private void OnEnable()
    {
        // auto assign
        if (interactor == null)
            interactor = FindFirstObjectByType<PlayerInteractor>();

        if (interactor == null || text == null)
        {
            return;
        }

        interactor.TargetChanged += Show;
        Show(interactor.CurrentTarget);
    }

    // MUST ALWAYS UNSUBSCRIBE
    private void OnDisable()
    {
        if (interactor != null)
            interactor.TargetChanged -= Show;
    }

    private void Show(IInteractable target)
    {
        if (target == null)
        {
            canvasGroup.alpha = 0f;
            return;
        }

        text.text = $"<b>{interactor.InteractKey}</b>  {target.Prompt}";
        canvasGroup.alpha = 1f;
    }
}

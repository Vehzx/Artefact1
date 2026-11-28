using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// one background cell of the inventory grid
public class SlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    // the cells background image, its colour is changed for the highlight
    [SerializeField] private Image background;

    [SerializeField] private Color validColour = new Color(0.35f, 0.75f, 0.35f, 1f);
    [SerializeField] private Color invalidColour = new Color(0.8f, 0.3f, 0.3f, 1f);

    private Color normalColour;
    private int index = -1;

    public int Index => index;

    // called on cell creation
    public void Init(int index)
    {
        this.index = index;

        if (background == null)
        {
            Debug.LogWarning($"'{name}' has no background image assigned, highlights will not show", this);
            return;
        }

        // remember the prefabs colour so highlights can be cleared back to it
        normalColour = background.color;
    }

    // null clears the highlight, true = item fits, false = item does not fit
    public void SetHighlight(bool? valid)
    {
        if (background == null)
            return;

        if (valid == null)
            background.color = normalColour;
        else
            background.color = valid.Value ? validColour : invalidColour;
    }

    // clearing pointerDrag cancels the drag
    public void OnBeginDrag(PointerEventData eventData) => eventData.pointerDrag = null;

    // must exist for OnBeginDrag to be called, does nothing
    public void OnDrag(PointerEventData eventData) { }
}

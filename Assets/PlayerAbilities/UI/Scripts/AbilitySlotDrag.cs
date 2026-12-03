using UnityEngine;
using UnityEngine.EventSystems;

namespace Talos.Abilities
{
    // Only ability cards have this component. Guns and dash stay in their groups.
    public sealed class AbilitySlotDrag : MonoBehaviour, IBeginDragHandler,
        IDragHandler, IEndDragHandler, IDropHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public PlayerHUD hud;
        public int slotIndex;

        private HudActionSlot card;
        private RectTransform ghost;
        private RectTransform canvas;
        private bool dragging;

        private void Awake()
        {
            card = GetComponent<HudActionSlot>();
        }

        private void Update()
        {
            // Resuming with Esc also cancels a drag that is still in progress.
            if (hud == null || !hud.CanMoveAbilities)
            {
                ClearGhost();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (hud == null || !hud.CanMoveAbilities ||
                hud.abilities.GetEquipped(slotIndex) == null ||
                eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            dragging = true;
            canvas = hud.GetComponent<RectTransform>();

            // This temporary icon follows the mouse. It cannot block the target
            // card's pointer events, so dropping on an empty slot still works.
            GameObject image = new GameObject("Dragged Ability", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ghost = image.GetComponent<RectTransform>();
            ghost.SetParent(canvas, false);
            ghost.sizeDelta = new Vector2(48f, 48f);
            UnityEngine.UI.Image icon = image.GetComponent<UnityEngine.UI.Image>();
            icon.sprite = card.icon.sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            MoveGhost(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging)
            {
                MoveGhost(eventData);
            }
        }

        private void MoveGhost(PointerEventData eventData)
        {
            if (ghost == null)
            {
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,
                eventData.position, eventData.pressEventCamera, out Vector2 position);
            ghost.anchoredPosition = position;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (hud == null || !hud.CanMoveAbilities || eventData.pointerDrag == null)
            {
                return;
            }

            AbilitySlotDrag source = eventData.pointerDrag.GetComponent<AbilitySlotDrag>();

            if (source != null && source.dragging && source.hud == hud)
            {
                hud.abilities.TrySwapSlots(source.slotIndex, slotIndex);
                hud.UpdateActions();
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            ClearGhost();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            card.isDropTarget = hud != null && hud.CanMoveAbilities;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            card.isDropTarget = false;
        }

        private void OnDisable()
        {
            ClearGhost();
        }

        private void ClearGhost()
        {
            dragging = false;

            if (ghost != null)
            {
                Destroy(ghost.gameObject);
            }

            if (card != null)
            {
                card.isDropTarget = false;
            }
        }
    }
}

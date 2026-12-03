using Talos.Abilities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Talos.Weapons
{
    // Gun cards can swap with other gun cards. They never accept ability drops.
    public class WeaponSlotDrag : MonoBehaviour, IBeginDragHandler, IDragHandler,
        IEndDragHandler, IDropHandler, IPointerClickHandler
    {
        public WeaponHUD hud;
        public int slotIndex;

        private HudActionSlot card;
        private RectTransform ghost;
        private bool dragging;

        private void Awake()
        {
            card = GetComponent<HudActionSlot>();
        }

        private void Update()
        {
            if (dragging && !hud.CanEditLoadout)
            {
                ClearGhost();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging)
            {
                return;
            }

            if (hud.CanEditLoadout)
            {
                hud.weapons.TryEquipNext(slotIndex);
            }
            else
            {
                hud.weapons.TrySelect(slotIndex);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!hud.CanEditLoadout || hud.weapons.GetEquipped(slotIndex) == null
                || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            dragging = true;
            GameObject obj = new GameObject("Dragged Weapon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            ghost = obj.GetComponent<RectTransform>();
            ghost.SetParent(hud.transform, false);
            ghost.sizeDelta = new Vector2(48f, 48f);

            UnityEngine.UI.Image icon = obj.GetComponent<UnityEngine.UI.Image>();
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
            RectTransform canvas = (RectTransform)hud.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,
                eventData.position, eventData.pressEventCamera, out Vector2 position);
            ghost.anchoredPosition = position;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (!hud.CanEditLoadout || eventData.pointerDrag == null)
            {
                return;
            }

            WeaponSlotDrag source = eventData.pointerDrag.GetComponent<WeaponSlotDrag>();

            if (source != null && source.dragging && source.hud == hud)
            {
                hud.weapons.TrySwapSlots(source.slotIndex, slotIndex);
                hud.RefreshCards();
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            ClearGhost();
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
        }
    }
}

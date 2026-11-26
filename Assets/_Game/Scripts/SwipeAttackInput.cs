using UnityEngine;
using UnityEngine.EventSystems;

namespace TowerTrials
{
    // The EventSystem uses the project's existing Input System UI actions for touch and mouse.
    public sealed class SwipeAttackInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public TowerGameController controller;
        private Vector2 start;
        private int? pointerId;
        private bool allowTap;
        public void OnPointerDown(PointerEventData eventData)
        {
            if (!controller.CanAim || pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left) return;
            pointerId = eventData.pointerId;
            start = eventData.position;
            allowTap = true;
            controller.PreviewSwipe(start, start);
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (pointerId != eventData.pointerId) return;
            // Once a finger leaves tap slop, returning to the press position cancels the drag.
            if (Vector2.Distance(start, eventData.position) > controller.TapSlop) allowTap = false;
            controller.PreviewSwipe(start, eventData.position, allowTap);
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            if (pointerId != eventData.pointerId) return;
            pointerId = null;
            controller.SubmitSwipe(start, eventData.position, allowTap);
        }
        public void CancelGesture()
        {
            if (!pointerId.HasValue) return;
            pointerId = null;
            if (controller != null) controller.CancelAim();
        }
        private void OnDisable() => CancelGesture();
        private void OnApplicationFocus(bool focused) { if (!focused) CancelGesture(); }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Loop 5 button press feedback: quick scale punch on press,
    /// restore on release. Added to every shell button by
    /// ShellUi.MakeButton (class-wide, audited in harness).
    /// </summary>
    public sealed class ButtonFx : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float PressedScale = 0.96f;
        private Vector3 _baseScale = Vector3.one;
        private bool _captured;

        public bool Pressed { get; private set; }

        private void Capture()
        {
            if (_captured) return;
            _baseScale = transform.localScale;
            _captured = true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            Capture();
            Pressed = true;
            transform.localScale = _baseScale * PressedScale;
        }

        public void OnPointerUp(PointerEventData eventData) => Release();
        public void OnPointerExit(PointerEventData eventData) => Release();

        private void Release()
        {
            Pressed = false;
            if (_captured) transform.localScale = _baseScale;
        }

        private void OnDisable() => Release();
    }
}

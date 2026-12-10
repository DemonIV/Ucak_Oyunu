using UnityEngine;
using UnityEngine.EventSystems;

namespace UcakOyunu.UI
{
    /// <summary>Şeffaf UI alanı: üzerinde sürükleyince hangar platformunu çevirir.</summary>
    public sealed class TurntableDragArea : MonoBehaviour, IDragHandler
    {
        [SerializeField] private HangarTurntable turntable;

        public void OnDrag(PointerEventData eventData)
        {
            if (turntable != null) turntable.Drag(eventData.delta.x);
        }
    }
}

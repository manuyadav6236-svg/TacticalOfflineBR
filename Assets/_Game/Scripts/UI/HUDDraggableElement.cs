using UnityEngine;
using UnityEngine.EventSystems;
using TacticalBR.Persistence;

namespace TacticalBR.UI
{
    /// <summary>
    /// Attach to any HUD button/widget so players can drag, select, resize (50%-200%),
    /// and adjust opacity (10%-100%) inside HUDEditorController.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class HUDDraggableElement : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler
    {
        [SerializeField] private string elementId;
        [SerializeField] private Vector2 defaultNormPos = new Vector2(0.5f, 0.5f);
        [Range(0.5f, 2.0f)][SerializeField] private float defaultScale = 1f;
        [Range(0.1f, 1.0f)][SerializeField] private float defaultOpacity = 0.85f;

        private RectTransform _rect;
        private CanvasGroup _canvasGroup;
        private HUDEditorController _editor;
        private Vector2 _normPos;
        private float _scale;
        private float _opacity;
        private bool _hidden;

        public string ElementId => string.IsNullOrEmpty(elementId) ? gameObject.name : elementId;
        public Vector2 NormPos => _normPos;
        public float Scale => _scale;
        public float Opacity => _opacity;
        public bool Hidden => _hidden;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
            _normPos = defaultNormPos;
            _scale = defaultScale;
            _opacity = defaultOpacity;
        }

        public void BindEditor(HUDEditorController editor) => _editor = editor;

        public void ApplyData(HUDElementLayoutData data, Rect safeAreaNorm)
        {
            if (data == null) return;
            _normPos = new Vector2(Mathf.Clamp(data.normX, 0.02f, 0.98f), Mathf.Clamp(data.normY, 0.02f, 0.98f));
            _scale = Mathf.Clamp(data.scale, 0.5f, 2.0f);
            _opacity = Mathf.Clamp(data.opacity, 0.1f, 1.0f);
            _hidden = data.hidden;

            ApplyVisualTransform(safeAreaNorm);
        }

        public void ResetToDefault(Rect safeAreaNorm)
        {
            _normPos = defaultNormPos;
            _scale = defaultScale;
            _opacity = defaultOpacity;
            _hidden = false;
            ApplyVisualTransform(safeAreaNorm);
        }

        public void SetScale(float scale)
        {
            _scale = Mathf.Clamp(scale, 0.5f, 2.0f);
            if (_rect != null) _rect.localScale = Vector3.one * _scale;
        }

        public void SetOpacity(float opacity)
        {
            _opacity = Mathf.Clamp(opacity, 0.1f, 1.0f);
            if (_canvasGroup != null) _canvasGroup.alpha = _opacity;
        }

        public void SetNormPosition(Vector2 norm, Rect safeAreaNorm)
        {
            _normPos = new Vector2(Mathf.Clamp(norm.x, 0.02f, 0.98f), Mathf.Clamp(norm.y, 0.02f, 0.98f));
            ApplyVisualTransform(safeAreaNorm);
        }

        public HUDElementLayoutData CaptureData()
        {
            return new HUDElementLayoutData
            {
                elementId = ElementId,
                normX = _normPos.x,
                normY = _normPos.y,
                scale = _scale,
                opacity = _opacity,
                hidden = _hidden
            };
        }

        private void ApplyVisualTransform(Rect safeAreaNorm)
        {
            if (_rect == null) _rect = GetComponent<RectTransform>();
            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();

            float anchorX = Mathf.Lerp(safeAreaNorm.xMin, safeAreaNorm.xMax, _normPos.x);
            float anchorY = Mathf.Lerp(safeAreaNorm.yMin, safeAreaNorm.yMax, _normPos.y);
            _rect.anchorMin = new Vector2(anchorX, anchorY);
            _rect.anchorMax = new Vector2(anchorX, anchorY);
            _rect.anchoredPosition = Vector2.zero;
            _rect.localScale = Vector3.one * _scale;

            _canvasGroup.alpha = _hidden ? 0f : _opacity;
            gameObject.SetActive(!_hidden || (_editor != null && _editor.IsEditMode));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_editor != null && _editor.IsEditMode)
                _editor.SelectElement(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_editor != null && _editor.IsEditMode)
                _editor.SelectElement(this);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_editor == null || !_editor.IsEditMode) return;
            _editor.HandleElementDragged(this, eventData.delta);
        }
    }
}

using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Bootstrapper {
    [RequireComponent(typeof(UIDocument))]
    public abstract class BootDecisionView : MonoBehaviour, IBootDecisionWindow {
        public UIDocument Document => GetComponent<UIDocument>();
        public bool IsDark => BootAppearance.IsDark;
        private bool? dark;
        public abstract Task<BootAction> ShowAsync(BootDecisionRequest request, CancellationToken token);
        protected virtual void Update() {
            var value = IsDark;
            if (dark == value) return;
            dark = value;
            ApplyTheme(value);
        }
        protected virtual void ApplyTheme(bool value) {
            Document.rootVisualElement.EnableInClassList("boot-dark", value);
            Document.rootVisualElement.EnableInClassList("boot-light", !value);
        }
    }
}
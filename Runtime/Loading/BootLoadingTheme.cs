using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Bootstrapper {
    [RequireComponent(typeof(BootLoadingView))]
    public class BootLoadingTheme : MonoBehaviour {
        private bool? dark;
        protected virtual void Update() {
            var value = BootAppearance.IsDark;
            if (dark == value) return;
            dark = value;
            var background = GetComponent<Image>();
            if (background != null) background.color = value ? new(.035f, .055f, .09f) : new(.96f, .97f, .99f);
            foreach (var label in GetComponentsInChildren<Text>(true)) label.color = value ? Color.white : new(.1f, .1f, .1f);
            var track = transform.Find("Progress track");
            if (track != null) track.GetComponent<Image>().color = value ? new(.16f, .2f, .27f) : new(.75f, .79f, .84f);
        }
    }
}
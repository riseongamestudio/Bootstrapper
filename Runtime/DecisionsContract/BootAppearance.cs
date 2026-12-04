using System;
using UnityEngine;

namespace RiseOn.Bootstrapper {
    internal static class BootAppearance {
        internal static Func<bool> readDark;
        internal static bool IsDark {
            get {
#if UNITY_EDITOR
                if (Application.isEditor) return UnityEditor.EditorGUIUtility.isProSkin;
#endif
                return (readDark ?? throw new PlatformNotSupportedException("Bootstrapper appearance supports Android and iOS."))();
            }
        }
    }
}
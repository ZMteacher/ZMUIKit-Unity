using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Zero-dependency runtime EventSystem input-module adapter supporting all three Unity Input configurations
    /// (Legacy Input Manager, Input System Package Only, and Both) without requiring a hard package dependency
    /// on <c>com.unity.inputsystem</c>.
    /// <para>
    /// Executes at <c>DefaultExecutionOrder(-1000)</c> (strictly before <see cref="EventSystem"/> updates):
    /// when a host project enables <b>New Input System Only</b> (<c>ENABLE_INPUT_SYSTEM &amp;&amp; !ENABLE_LEGACY_INPUT_MANAGER</c>),
    /// automatically strips <see cref="StandaloneInputModule"/> and attaches <c>InputSystemUIInputModule</c>
    /// with default UI actions so mouse, touch, drag, scroll, and keyboard work out of the box with zero
    /// <see cref="InvalidOperationException"/>.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(EventSystem))]
    [AddComponentMenu("ZMUIKit/System/ZM EventSystem Input Adapter")]
    public sealed class ZMEventSystemInputAdapter : MonoBehaviour
    {
        private const string InputSystemUiModuleTypeName = "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem";
        private const string InputSystemKeyboardTypeName = "UnityEngine.InputSystem.Keyboard, Unity.InputSystem";

        private static bool s_InputSystemTypesResolved;
        private static Type s_InputSystemUiModuleType;
        private static PropertyInfo s_ActionsAssetProp;
        private static MethodInfo s_AssignDefaultActionsMethod;

        private static bool s_KeyboardReflectionResolved;
        private static PropertyInfo s_KeyboardCurrentProp;
        private static PropertyInfo s_EscapeKeyProp;
        private static PropertyInfo s_WasPressedThisFrameProp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_InputSystemTypesResolved = false;
            s_InputSystemUiModuleType = null;
            s_ActionsAssetProp = null;
            s_AssignDefaultActionsMethod = null;

            s_KeyboardReflectionResolved = false;
            s_KeyboardCurrentProp = null;
            s_EscapeKeyProp = null;
            s_WasPressedThisFrameProp = null;
        }

        private void Awake()
        {
            EnsureCompatibleInputModule(gameObject);
        }

        /// <summary>
        /// Ensures <paramref name="eventSystemGo"/> has an input module compatible with the project's active
        /// Input Handling mode (Legacy / Input System Package / Both) and attaches this adapter.
        /// </summary>
        public static void EnsureEventSystemInputModule(GameObject eventSystemGo)
        {
            if (eventSystemGo == null) return;
            if (eventSystemGo.GetComponent<EventSystem>() == null)
            {
                eventSystemGo.AddComponent<EventSystem>();
            }
            if (eventSystemGo.GetComponent<ZMEventSystemInputAdapter>() == null)
            {
                eventSystemGo.AddComponent<ZMEventSystemInputAdapter>();
            }
            EnsureCompatibleInputModule(eventSystemGo);
        }

        /// <summary>
        /// Configures the active <see cref="BaseInputModule"/> on <paramref name="eventSystemGo"/> according to
        /// the project's Player Settings Active Input Handling mode.
        /// </summary>
        public static void EnsureCompatibleInputModule(GameObject eventSystemGo)
        {
            if (eventSystemGo == null) return;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            // New Input System Only: remove StandaloneInputModule BEFORE EventSystem's first Update()
            // so StandaloneInputModule.UpdateModule() never throws InvalidOperationException.
            StandaloneInputModule[] legacyModules = eventSystemGo.GetComponents<StandaloneInputModule>();
            for (int i = 0; i < legacyModules.Length; i++)
            {
                if (legacyModules[i] == null) continue;
                legacyModules[i].enabled = false;
                DestroyImmediate(legacyModules[i]);
            }

            Type inputSystemUiType = ResolveInputSystemUiModuleType();
            if (inputSystemUiType != null)
            {
                Component mod = eventSystemGo.GetComponent(inputSystemUiType);
                if (mod == null)
                {
                    mod = eventSystemGo.AddComponent(inputSystemUiType);
                }

                if (mod != null)
                {
                    EnsureDefaultUiActionsAssigned(mod);
                }
            }
#else
            // Legacy Input Manager or Both: keep existing BaseInputModule or attach StandaloneInputModule.
            if (eventSystemGo.GetComponent<BaseInputModule>() == null)
            {
                eventSystemGo.AddComponent<StandaloneInputModule>();
            }
#endif

            EventSystem es = eventSystemGo.GetComponent<EventSystem>();
            if (es != null)
            {
                es.UpdateModules();
            }
        }

        /// <summary>
        /// Cross-input-system Escape / Android Back key check.
        /// Never throws <see cref="InvalidOperationException"/> under New Input System Only.
        /// </summary>
        public static bool WasEscapePressedThisFrame()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#elif ENABLE_INPUT_SYSTEM
            try
            {
                ResolveKeyboardReflection();
                if (s_KeyboardCurrentProp == null || s_EscapeKeyProp == null || s_WasPressedThisFrameProp == null)
                {
                    return false;
                }
                object keyboard = s_KeyboardCurrentProp.GetValue(null);
                if (keyboard == null) return false;
                object escKey = s_EscapeKeyProp.GetValue(keyboard);
                if (escKey == null) return false;
                object pressed = s_WasPressedThisFrameProp.GetValue(escKey);
                return pressed is bool b && b;
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        private static Type ResolveInputSystemUiModuleType()
        {
            if (s_InputSystemTypesResolved) return s_InputSystemUiModuleType;
            s_InputSystemTypesResolved = true;

            s_InputSystemUiModuleType = Type.GetType(InputSystemUiModuleTypeName, throwOnError: false);
            if (s_InputSystemUiModuleType == null)
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    s_InputSystemUiModuleType = assemblies[i].GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule", throwOnError: false);
                    if (s_InputSystemUiModuleType != null) break;
                }
            }

            if (s_InputSystemUiModuleType != null)
            {
                s_ActionsAssetProp = s_InputSystemUiModuleType.GetProperty("actionsAsset", BindingFlags.Instance | BindingFlags.Public);
                s_AssignDefaultActionsMethod = s_InputSystemUiModuleType.GetMethod("AssignDefaultActions", BindingFlags.Instance | BindingFlags.Public);
            }

            return s_InputSystemUiModuleType;
        }

        private static void EnsureDefaultUiActionsAssigned(Component inputSystemUiModule)
        {
            try
            {
                if (s_AssignDefaultActionsMethod == null) return;
                object existingAsset = s_ActionsAssetProp != null ? s_ActionsAssetProp.GetValue(inputSystemUiModule) : null;
                if (existingAsset == null)
                {
                    s_AssignDefaultActionsMethod.Invoke(inputSystemUiModule, null);
                }
            }
            catch
            {
                // Ignore if Unity's InputSystemUIInputModule already initialized default actions internally
            }
        }

        private static void ResolveKeyboardReflection()
        {
            if (s_KeyboardReflectionResolved) return;
            s_KeyboardReflectionResolved = true;

            Type kbType = Type.GetType(InputSystemKeyboardTypeName, throwOnError: false);
            if (kbType == null)
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    kbType = assemblies[i].GetType("UnityEngine.InputSystem.Keyboard", throwOnError: false);
                    if (kbType != null) break;
                }
            }

            if (kbType == null) return;
            s_KeyboardCurrentProp = kbType.GetProperty("current", BindingFlags.Static | BindingFlags.Public);
            s_EscapeKeyProp = kbType.GetProperty("escapeKey", BindingFlags.Instance | BindingFlags.Public);
            if (s_EscapeKeyProp != null)
            {
                s_WasPressedThisFrameProp = s_EscapeKeyProp.PropertyType.GetProperty("wasPressedThisFrame", BindingFlags.Instance | BindingFlags.Public);
            }
        }
    }
}

# 05 - Third-Party Commercial SPI Adapters

Drop-in source templates adapting `ZMUIKit`'s L4 SPI interfaces (`IUIAssetProvider`, `IUILocalizationBridge`, `IUITweenDriver`, `IUIAudioPlayer`) to mainstream commercial Unity middleware.

All adapters are guarded by conditional compilation symbols so importing this sample produces **zero compilation errors** when the corresponding third-party package is not installed:

| Adapter File | Interface | Activation Macro |
| :--- | :--- | :--- |
| `AddressablesAssetProvider.cs` | `IUIAssetProvider` | `ZM_UIKIT_ADDRESSABLES` |
| `YooAssetProvider.cs` | `IUIAssetProvider` | `ZM_UIKIT_YOOASSET` |
| `UnityLocalizationBridge.cs` | `IUILocalizationBridge` | `ZM_UIKIT_UNITY_LOCALIZATION` *(auto-defined via asmdef when `com.unity.localization >= 1.3.0` is installed)* |
| `DOTweenDriver.cs` | `IUITweenDriver` | `ZM_UIKIT_DOTWEEN` |
| `LitMotionTweenDriver.cs` | `IUITweenDriver` | `ZM_UIKIT_LITMOTION` *(auto-defined via asmdef when `com.annulusgames.lit-motion >= 1.0.0` is installed)* |
| `WwiseAudioPlayer.cs` | `IUIAudioPlayer` | `ZM_UIKIT_WWISE` |
| `FMODAudioPlayer.cs` | `IUIAudioPlayer` | `ZM_UIKIT_FMOD` |

## Example Registration

```csharp
#if ZM_UIKIT_ADDRESSABLES
ZMUIKitServices.RegisterAssetProvider(new AddressablesAssetProvider());
#endif
#if ZM_UIKIT_UNITY_LOCALIZATION
ZMUIKitServices.RegisterLocalizationBridge(new UnityLocalizationBridge("UI_Strings"));
#endif
#if ZM_UIKIT_DOTWEEN
ZMUIKitServices.RegisterTweenDriver(new DOTweenDriver());
#endif
#if ZM_UIKIT_WWISE
ZMUIKitServices.RegisterAudioPlayer(new WwiseAudioPlayer(uiAudioEmitterGameObject));
#endif
```

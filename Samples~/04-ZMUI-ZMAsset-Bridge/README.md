# 04 - ZMUI & ZMAsset Synergy Bridge

Zero-overhead integration kit connecting **`ZMUIKit`** with the **ZM Ecosystem (`ZMUI` Window Framework + `ZMAsset` Hot-Update AssetBundle Framework)**.

## Included Modules

1. **`Editor/ZMUIKitCodegenRulesTemplate.cs`**:
   - Extends `ZMUI`'s automated UI Window code generator to recognize `[ZMText]`, `[ZMBtn]`/`[ZMButton]`, `[ZMEmojiBtn]`, `[ZMImg]`/`[ZMImage]`, `[ZMInput]`, `[ZMDropdown]`, `[ZMToggle]`, `[ZMTab]`, `[ZMBar]`, `[ZMLoopScrollView]`, `[ZMMarquee]`, `[ZMRadar]`, and `[ZMRedDot]` node prefixes, generating strongly-typed fields, event bindings, and lifecycle cleanups.
   - Pairs directly with the built-in **`ZMUIBindHelperWindow`** (natively embedded in **`ZMUI -> Control Center`**) and Hierarchy right-click **`GameObject -> ZMUIKit -> Add [ZM] Bind Prefix`** for zero-`transform.Find` `[SerializeField]` binder generation and one-click `ZMUIFrameWork` mapping dictionary export.
2. **`Runtime/ZMUIWindowBridgeTemplate.cs`**:
   - Connects `ZMUI` `WindowBase.SetVisible` / `SmartShowHide` to `ZMWindowVisibilityScope` (auto-suspending `ZMText` typewriter, `ZMButton` long-press/scale, `ZMInput` keyboard monitoring, and `ZMLoopScrollView` inertia), `ZMWindowAssetScope` (bulk handle cleanup on window destroy/recycle), and `ZMNavigationGroup` modal focus stack.
3. **`Runtime/ZMAssetProvider.cs`**:
   - Complete `IUIAssetProvider` adapter for `ZMAsset` with slot-reusing `(NativeId, Version)` generation guards preventing double-release and AssetBundle reference count leaks.

## Setup

```csharp
// In GameEntry / Startup:
ZMUIKitServices.RegisterAssetProvider(new ZMAssetProvider());

// In ZMUI WindowBase.SetVisible(bool visible, bool isSmartHide):
ZMUIWindowBridgeTemplate.NotifyWindowVisibility(gameObject, visible, isSmartHide);

// In ZMUI WindowBase.OnDestroy() or Pool Recycle:
ZMUIWindowBridgeTemplate.ReleaseWindowAssets(gameObject);
```

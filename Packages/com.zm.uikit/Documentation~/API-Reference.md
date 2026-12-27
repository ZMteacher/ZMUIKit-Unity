# ZMUIKit 全量精确 API 与 `[SerializeField]` 参考字典 (`v1.1.0`)

> 本文档为 **`com.zm.uikit`** 的权威源码级 API 与底层序列化字段对照字典，完整覆盖 **21 个运行时组件**、**7 个微内核与协同作用域模块**、**4 大 SPI 协议**、**`ZMUIFactory` 成品控件工厂** 与 **`ZMUIKitAgentCLI` AI 无头工具链**。所有公开签名与 `[SerializeField]` 字段名均与当前 C# 源码 100% 精确一致。

---

## 一、21 个运行时组件（`namespace ZM.UIKit.Components`）

### 1. `ZMText`
- **继承**：`TextMeshProUGUI, IZMTickable, IZMWindowVisibilityObserver, ITextPreprocessor`
- **性能标签**：`[0-GC]` `[按需 Tick]` `[材质哈希池]`
- **核心公开 API**：
  - 数值与时间（0-GC 直写 `SetCharArray`）：
    - `void SetInt(long value, bool useThousandsSeparator = false)`
    - `void SetFloat(double value, int decimals = 2, bool trimTrailingZeros = false)`
    - `void SetCountdown(int totalSeconds, ZMTimeFormat format = ZMTimeFormat.HHMMSS)`
    - `void SetAbbreviated(long value, ZMAbbrevLocale locale = ZMAbbrevLocale.Auto, int decimals = 1)` / `SetAbbreviatedNumber(...)`
    - `void RollNumber(long from, long to, float duration, bool abbreviated = false, ZMAbbrevLocale locale = ZMAbbrevLocale.Auto, int decimals = 1, bool useThousandsSeparator = false, Action onComplete = null)`
    - `void RollNumberTo(long target, float duration, ...)` / `void SkipNumberRoll()`
  - 描边与阴影（`ZMTextOutlineMode`：`Outer` 1-Pass 默认 / `Center` 1-Pass / `Inner` 1-Pass / `OuterTwoPass` 2-Pass 阿语连笔专用）：
    - `void SetOutline(bool enabled, Color outlineColor, float width = 0.18f, ZMTextOutlineMode mode = ZMTextOutlineMode.Outer)`
    - `void SetShadow(bool enabled, Color shadowColor, Vector2 offset, float softness = 0.2f)`
    - `void ApplyOutlineAndShadow()`
    - 属性：`UseOutline`, `OutlineMode`, `OutlineColor`, `OutlineWidth`, `UseShadow`, `ShadowColor`, `ShadowOffset`, `ShadowSoftness`
  - 全球化、打字机与 `<zmbtn>` 内嵌按钮：
    - `bool EnableArabicRtl`, `bool EnableEmojiPreprocess`, `bool EnableInlineButtons`
    - `InlineButtonClickEvent OnInlineButtonClicked` (`UnityEvent<string, ZMEmojiButton>`)
    - `void SyncInlineButtonsImmediate()` / `ZMEmojiButton GetActiveInlineButton(int index)`
    - `void ApplyStylePreset(ZMTextStylePreset preset)` / `void SetLocalizationKey(string key)` / `void RefreshLocalization()`
    - `void PlayTypewriter(float charsPerSecond, Action onComplete = null)` / `void SkipTypewriter()`
    - `static void SetGlobalRtlPreprocessor(IZMTextPreprocessor preprocessor)` / `void SetCustomPreprocessor(IZMTextPreprocessor preprocessor)`
- **底层 `[SerializeField]` 字段对照**：
  `m_StylePreset`, `m_LocalizationKey`, `m_UseGlobalFontScale`, `m_EnableEmojiPreprocess`, `m_StripRegionFlags`, `m_EnableRtlPreprocess`, `m_EnableArabicRtl`, `m_EnableInlineButtons`, `m_OnInlineButtonClicked`, `m_UseOutline`, `m_OutlineMode`, `m_OutlineColor`, `m_OutlineWidth`, `m_UseShadow`, `m_ShadowColor`, `m_ShadowOffset`, `m_ShadowSoftness`
- **最短示例**：
  ```csharp
  goldText.SetOutline(true, Color.black, 0.2f, ZMTextOutlineMode.Outer);
  goldText.RollNumberTo(2500000, duration: 0.45f, abbreviated: true);
  ```

### 2. `ZMImage`
- **继承**：`UnityEngine.UI.Image`
- **性能标签**：`[0-GC]` `[1-DrawCall SDF]`
- **枚举**：`ZMShapeMode { None = 0, RoundedRect = 1, Circle = 2 }`、`ZMMirrorMode { None = 0, Horizontal = 1, Vertical = 2, Quad = 3 }`
- **核心公开 API**：
  - 属性：`ShapeMode`, `CornerRadii` (`Vector4` TL/TR/BR/BL), `OutlineWidth`, `OutlineColor` (`Color32`), `GrayscaleWeight` (`0..1`), `MirrorMode`, `UsesSdfShader`
  - 方法：`void SetCornerRadii(float uniformRadius)`, `void SetOutline(float width, Color32 outlineColor)`, `void SetSpriteAsync(string assetKey, bool setNativeSize = false, CancellationToken ct = default)`, `static void SetGrayscaleRecursive(GameObject root, float weight)`
- **底层 `[SerializeField]` 字段对照**：
  `m_ShapeMode`, `m_CornerRadii`, `m_OutlineWidth`, `m_OutlineColor`, `m_EdgeSoftness`, `m_GrayscaleWeight`, `m_MirrorMode`
- **最短示例**：
  ```csharp
  cardBg.ShapeMode = ZMShapeMode.RoundedRect;
  cardBg.SetCornerRadii(14f);
  cardBg.SetOutline(1.5f, new Color32(63, 87, 125, 255));
  ```

### 3. `ZMRawImage`
- **继承**：`UnityEngine.UI.RawImage`
- **性能标签**：`[0-GC]` `[1-DrawCall SDF]`
- **核心公开 API**：
  - 属性：`ShapeMode`, `CornerRadii`, `OutlineWidth`, `OutlineColor`, `GrayscaleWeight`, `UsesSdfShader`
  - 方法：`void SetCornerRadii(float uniformRadius)`, `void SetTextureAsync(string assetKey, bool setNativeSize = false, CancellationToken ct = default)`
- **底层 `[SerializeField]` 字段对照**：
  `m_ShapeMode`, `m_CornerRadii`, `m_OutlineWidth`, `m_OutlineColor`, `m_EdgeSoftness`, `m_GrayscaleWeight`
- **最短示例**：
  ```csharp
  avatar.ShapeMode = ZMShapeMode.Circle;
  avatar.SetTextureAsync("avatars/hero_01");
  ```

### 4. `ZMButton`
- **继承**：`UnityEngine.UI.Button, IBeginDragHandler, IDragHandler, IEndDragHandler, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[按需 Tick]` `[0-Update]`
- **核心公开 API**：
  - 静态：`static float GlobalDefaultCooldown`
  - 事件：`event Action OnDoubleClick`, `event Action OnLongPressStart`, `event Action<int> OnLongPressRepeat`, `event Action OnLongPressEnd`
  - 属性：`EffectiveCooldown`, `EnablePressScale`, `PressedScale`, `ScaleDuration`, `SoundMode`, `SoundKey`
- **底层 `[SerializeField]` 字段对照**：
  `m_CooldownOverride`, `m_EnableDoubleClick`, `m_DoubleClickInterval`, `m_EnableLongPress`, `m_LongPressThreshold`, `m_LongPressRepeat`, `m_RepeatInitialInterval`, `m_RepeatMinInterval`, `m_RepeatAccelFactor`, `m_CancelDragThresholdMm`, `m_PassDragToParentScroll`, `m_EnablePressScale`, `m_PressedScale`, `m_ScaleDuration`, `m_SoundMode`, `m_SoundKey`
- **最短示例**：
  ```csharp
  upgradeBtn.OnLongPressRepeat += repeatCount => UpgradeOnce();
  upgradeBtn.targetGraphic.raycastPadding = new Vector4(-12f, -12f, -12f, -12f);
  ```

### 5. `ZMEmojiButton`
- **继承**：`ZMButton`
- **性能标签**：`[0-GC 计数]` `[按需 Tick]` `[1-DrawCall SDF]`
- **枚举**：`ZMEmojiButtonMode { Capsule = 0, EmojiIcon = 1, Reaction = 2 }`、`ZMEmojiButtonStyle { Primary = 0, Danger = 1, Gold = 2, Success = 3, Subtle = 4 }`
- **核心公开 API**：
  - 事件：`ReactionToggledEvent OnReactionToggled` (`UnityEvent<bool, int>`)
  - 属性：`Mode`, `Style`, `Emoji`, `LabelText`, `InlineButtonId`, `ReactionCount`, `IsReacted`, `BackgroundImage`, `ContentText`, `AutoExpandIconHitPadding`, `IconHitPadding`
  - 方法：`EnsureVisualChildren(TMP_FontAsset fontAsset = null)`, `ConfigureCapsule(...)`, `ConfigureEmojiIcon(...)`, `ConfigureReaction(...)`, `SetReaction(int count, bool isReacted, bool notify = false)`, `ToggleReaction()`, `RefreshVisuals()`
- **底层 `[SerializeField]` 字段对照**：
  `m_Mode`, `m_Style`, `m_Emoji`, `m_LabelText`, `m_InlineButtonId`, `m_ReactionCount`, `m_IsReacted`, `m_OnReactionToggled`, `m_BackgroundImage`, `m_ContentText`, `m_AutoExpandIconHitPadding`, `m_IconHitPadding`
- **最短示例**：
  ```csharp
  reactBtn.ConfigureReaction("👍", 12, isReacted: false);
  reactBtn.OnReactionToggled.AddListener((isOn, cnt) => Debug.Log($"{isOn}:{cnt}"));
  ```

### 6. `ZMInput`
- **继承**：`TMP_InputField, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[字素簇安全]` `[按需 Tick]`
- **核心公开 API**：
  - 属性：`SafeGraphemeLimit`, `LengthCountMode` (`ZMLengthCountMode`), `AvoidanceTarget`
  - 方法：`int GetGraphemeCount()`, `string SanitizeAndClampText(string rawText)`, `void SetTextSafe(string newText)`, `void InsertTextAtCaret(string insertion)`, `static float ComputeAvoidanceOffsetY(...)`
- **底层 `[SerializeField]` 字段对照**：
  `m_SafeGraphemeLimit`, `m_CountMode`, `m_EnableKeyboardAvoidance`, `m_AvoidanceTarget`, `m_KeyboardExtraPadding`, `m_AvoidanceTweenDuration`
- **最短示例**：
  ```csharp
  nameInput.SafeGraphemeLimit = 12;
  nameInput.InsertTextAtCaret("🔥");
  ```

### 7. `ZMToggle`
- **继承**：`Selectable, IPointerClickHandler, ISubmitHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[按需 Tick]` `[零代码视觉联动]`
- **核心公开 API**：
  - 拦截/事件：`Func<ZMToggle, bool> CanToggle`, `ToggleEvent OnValueChanged` (`UnityEvent<bool>`)
  - 属性：`IsOn`, `Group` (`ZMTabGroup`), `ActiveObjects`, `InactiveObjects`, `TargetColorGraphic`, `UseColorTransition`, `OnColor`, `OffColor`, `TargetText`, `UseTextStyleTransition`, `TextOnColor`, `TextOffColor`, `BoldWhenOn`, `OnTextScale`, `EnablePressScale`, `PressedScale`, `EffectiveCooldown`, `CooldownOverride`, `SoundMode`, `SoundKey`
  - 方法：`void SetIsOn(bool value, bool sendCallback = true)`, `void SetIsOnWithoutNotify(bool value)`, `void RefreshVisuals()`
- **底层 `[SerializeField]` 字段对照**：
  `m_IsOn`, `m_Group`, `m_ActiveObjects`, `m_InactiveObjects`, `m_UseColorTransition`, `m_TargetColorGraphic`, `m_OnColor`, `m_OffColor`, `m_UseTextStyleTransition`, `m_TargetText`, `m_TextOnColor`, `m_TextOffColor`, `m_BoldWhenOn`, `m_OnTextScale`, `m_EnablePressScale`, `m_PressedScale`, `m_ScaleDuration`, `m_CooldownOverride`, `m_SoundMode`, `m_SoundKey`, `m_OnValueChanged`
- **最短示例**：
  ```csharp
  muteToggle.CanToggle = _ => !isLocked;
  muteToggle.OnValueChanged.AddListener(isOn => AudioListener.pause = isOn);
  ```

### 8. `ZMTabGroup`
- **继承**：`MonoBehaviour, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[按需 Tick]` `[平滑滑块]`
- **核心公开 API**：
  - 拦截/事件：`Func<int, int, bool> OnBeforeSwitch`, `TabChangedEvent OnTabChanged` (`UnityEvent<int>`)
  - 属性：`SelectedIndex`, `Toggles`, `IsIndicatorAnimating`, `AllowSwitchOff`, `AutoCollectChildren`, `DefaultIndex`, `Indicator`, `MatchIndicatorWidth`, `IndicatorWidthPadding`, `IndicatorDuration`
  - 方法：`void CollectToggles()`, `void RegisterToggle(ZMToggle)`, `void UnregisterToggle(ZMToggle)`, `bool SelectIndex(int index, bool instant = false)`, `bool TrySelectToggle(ZMToggle, bool instant = false)`
- **底层 `[SerializeField]` 字段对照**：
  `m_AutoCollectChildren`, `m_Toggles`, `m_AllowSwitchOff`, `m_DefaultIndex`, `m_Indicator`, `m_MatchIndicatorWidth`, `m_IndicatorWidthPadding`, `m_IndicatorDuration`, `m_OnTabChanged`
- **最短示例**：
  ```csharp
  tabGroup.OnBeforeSwitch = (from, to) => IsTabUnlocked(to);
  tabGroup.SelectIndex(0, instant: true);
  ```

### 9. `ZMProgressBar`（含 `ZMSlider` 模式）
- **继承**：`MonoBehaviour, IZMTickable, IZMWindowVisibilityObserver, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler`
- **性能标签**：`[0-GC 文本]` `[按需 Tick]` `[1-DrawCall SDF]`
- **枚举**：`ZMProgressBufferMode { None = 0, DamageCatchUp = 1, GainPreview = 2 }`、`ZMProgressTextFormat { None = 0, Percent = 1, CurrentOverMax = 2, CurrentOnly = 3 }`
- **核心公开 API**：
  - 事件：`ProgressChangedEvent OnValueChanged` (`UnityEvent<float>`)
  - 属性：`BackgroundImage`, `FillImage`, `BufferImage`, `ValueText`, `HandleRect`, `MinValue`, `Value`, `MaxValue`, `NormalizedValue`, `DisplayedFillNormalized`, `DisplayedBufferNormalized`, `IsAnimating`, `IsDragging`, `BufferMode`, `TextFormat`, `ProtectLowProgressRadius`, `BaseCornerRadius`, `BufferHoldDelay`, `BufferCatchUpSpeed`, `InteractableDrag`, `WholeNumbers`, `HandlePressScale`
  - 方法：`SetRange(float value, float maxValue, bool instant = false)`, `SetRange(float value, float maxValue, bool instant, float minValue)`, `SetNormalized(float normalized, bool instant = false)`, `SetValue(float value, bool instant = false)`, `PlayCrossLevel(int levelUps, float finalNormalized, float durationPerLevel, Action<int> onLevelUp = null, Action onAllComplete = null)`, `RefreshValueTextZeroGc(float normalizedOverride)`
- **底层 `[SerializeField]` 字段对照**：
  `m_BackgroundImage`, `m_FillImage`, `m_BufferImage`, `m_ValueText`, `m_MinValue`, `m_Value`, `m_MaxValue`, `m_BufferMode`, `m_SmoothDuration`, `m_BufferHoldDelay`, `m_BufferCatchUpSpeed`, `m_ProtectLowProgressRadius`, `m_BaseCornerRadius`, `m_TextFormat`, `m_InteractableDrag`, `m_HandleRect`, `m_WholeNumbers`, `m_HandlePressScale`, `m_HandleScaleDuration`, `m_OnValueChanged`
- **最短示例**：
  ```csharp
  hpBar.SetRange(650f, 1000f, instant: false);
  volumeSlider.InteractableDrag = true;
  ```

### 10. `ZMDropdown`
- **继承**：`Selectable, IPointerClickHandler, ISubmitHandler, ICancelHandler, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[独立 Sub-Canvas]` `[0-Overdraw 遮罩]` `[按需 Tick]`
- **核心公开 API**：
  - 常量：`DefaultSubCanvasSortingOrder = 28500`
  - 事件：`DropdownEvent OnValueChanged` (`UnityEvent<int>`)
  - 属性：`BackgroundImage`, `CaptionText`, `ArrowRect`, `Options`, `Value`, `CurrentOptionText`, `IsExpanded`, `IsFlippedUpward`, `DropdownSubCanvas`, `DismissBackdrop`, `DropdownPanelRect`, `ActiveOptionRowCount`, `PooledOptionRowCount`, `SortingOrder`, `MaxVisibleOptions`, `OptionItemHeight`, `DropdownGap`, `ScreenPadding`, `ItemFontSize`
  - 方法：`SetOptions(IList<string> options, int initialIndex = 0, bool notify = false)`, `AddOptions(IList<string>)`, `ClearOptions()`, `SetValueWithoutNotify(int index)`, `RefreshShownValue()`, `Toggle()`, `Show(bool instant = false)`, `Hide(bool instant = false)`
- **底层 `[SerializeField]` 字段对照**：
  `m_BackgroundImage`, `m_CaptionText`, `m_ArrowRect`, `m_Options`, `m_Value`, `m_SortingOrder`, `m_MaxVisibleOptions`, `m_OptionItemHeight`, `m_DropdownGap`, `m_ScreenPadding`, `m_PanelCornerRadius`, `m_PanelBackgroundColor`, `m_PanelOutlineColor`, `m_ItemNormalColor`, `m_ItemHoverColor`, `m_ItemSelectedColor`, `m_ItemTextColor`, `m_ItemSelectedTextColor`, `m_ItemFontSize`, `m_ArrowAnimDuration`, `m_EnablePressScale`, `m_PressedScale`, `m_ScaleDuration`, `m_SoundMode`, `m_SoundKey`, `m_OnValueChanged`
- **最短示例**：
  ```csharp
  qualityDropdown.SetOptions(new[] { "极高", "流畅", "省电" }, initialIndex: 0);
  qualityDropdown.OnValueChanged.AddListener(idx => ApplyQuality(idx));
  ```

### 11. `ZMLoopScrollView`
- **继承**：`MonoBehaviour, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[0-GC]` `[按需 Tick]` `[多模板分桶池]`
- **枚举**：`ZMScrollDirection { Vertical = 0, Horizontal = 1 }`
- **核心公开 API**：
  - 委托：`Func<int, float> ItemSizeProvider`, `Func<int, int> ItemTemplateIndexProvider`, `Action<int, GameObject> OnBindItem`, `Action<int, RectTransform> OnBindItemRect`, `Action<int, RectTransform> OnRecycleItem`
  - 属性：`ScrollRect`, `ItemTemplate`, `ItemTemplates`, `TemplateCount`, `Direction`, `DefaultItemSize`, `Spacing`, `ConstraintCount`, `CrossAxisSpacing`, `FixedCrossAxisItemSize`, `Padding`, `BufferCount`, `ItemCount`, `ActiveItemCount`, `PooledItemCount`
  - 方法：
    - `void SetItemTemplates(params RectTransform[] templates)`
    - `void SetItemCount(int count, bool keepPosition = false)`（`keepPosition=true` 时原位更新零闪烁）
    - `void AppendItems(int addCount, bool scrollToBottomIfNearEnd = false, float nearEndThreshold = 32f)`（`O(addCount)` 增量追加，已有可见节点 0 回收 0 重绑）
    - `void RefreshItem(int index)`（精准单条重绑，0 布局重算）
    - `void UpdateItemSize(int index)`（单条变高/折叠局部重算前缀和并就地挪坐标）
    - `void RefreshVisibleItems()` / `void ScrollToIndex(int index, float duration = 0f)` / `void ScrollToEnd(float duration = 0f)`
    - `int GetPooledItemCount(int templateIndex)` / `bool TryGetActiveItem(int index, out RectTransform item)`
- **底层 `[SerializeField]` 字段对照**：
  `m_ScrollRect`, `m_ItemTemplate`, `m_ItemTemplates`, `m_Direction`, `m_DefaultItemSize`, `m_Spacing`, `m_ConstraintCount`, `m_CrossAxisSpacing`, `m_FixedCrossAxisItemSize`, `m_Padding`, `m_BufferCount`
- **最短示例**：
  ```csharp
  loopScroll.SetItemTemplates(sysTpl, chatTpl);
  loopScroll.ItemTemplateIndexProvider = idx => data[idx].Type;
  loopScroll.ItemSizeProvider = idx => data[idx].Height;
  loopScroll.SetItemCount(data.Count);
  // 聊天收到新消息：
  loopScroll.AppendItems(1, scrollToBottomIfNearEnd: true);
  ```

### 12. `ZMMarquee`
- **继承**：`UIBehaviour, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[按需 Tick]` `[未超框 0-CPU 休眠]`
- **核心公开 API**：`Viewport`, `Text`, `ScrollSpeed`, `EdgePauseDuration`, `LoopSpacing`, `ReverseDirection`, `AutoDetectRtl`, `CenterWhenIdle`, `IsScrolling`, `ScrollOffset`, `MeasuredTextWidth`, `MeasuredViewportWidth`, `SetText(string content)`, `EvaluateScrollNeed()`
- **底层 `[SerializeField]` 字段对照**：`m_Viewport`, `m_Text`, `m_ScrollSpeed`, `m_EdgePauseDuration`, `m_LoopSpacing`, `m_ReverseDirection`, `m_AutoDetectRtl`, `m_CenterWhenIdle`
- **最短示例**：`marquee.SetText("全服公告：新赛季已开启！");`

### 13. `ZMPolygonImage`
- **继承**：`MaskableGraphic, IZMTickable, IZMWindowVisibilityObserver`
- **性能标签**：`[0-GC]` `[1-DrawCall]` `[按需 Tick]`
- **核心公开 API**：`MinSides = 3`, `MaxSides = 12`, `Sides`, `StartAngleDegrees`, `CenterColor`, `OuterColor`, `DrawOutline`, `OutlineWidth`, `OutlineColor`, `DrawWebGrid`, `WebRings`, `DrawAxisSpokes`, `WebLineWidth`, `WebLineColor`, `DefaultAnimationDuration`, `IsAnimating`, `GetDisplayedValue(int index)`, `SetValues(IReadOnlyList<float> values, bool animated = true, float duration = -1f)`
- **底层 `[SerializeField]` 字段对照**：`m_Sides`, `m_StartAngleDegrees`, `m_Values`, `m_CenterColor`, `m_OuterColor`, `m_DrawOutline`, `m_OutlineWidth`, `m_OutlineColor`, `m_DrawWebGrid`, `m_WebRings`, `m_DrawAxisSpokes`, `m_WebLineWidth`, `m_WebLineColor`, `m_DefaultAnimationDuration`
- **最短示例**：`radar.SetValues(new[] { 0.9f, 0.7f, 0.85f, 0.6f, 0.8f, 0.75f }, animated: true);`

### 14. `ZMEmojiPicker`
- **继承**：`MonoBehaviour`
- **性能标签**：`[开箱全彩 Emoji]`
- **核心公开 API**：`event Action<string> OnEmojiSelected`, `SpriteAsset`, `TargetInput`, `RecentCodePoints`, `ConfigureContainers(RectTransform grid, RectTransform recent = null)`, `Rebuild()`, `SelectCodePoint(int codePoint)`
- **底层 `[SerializeField]` 字段对照**：`m_SpriteAsset`, `m_TargetInput`, `m_GridContainer`, `m_RecentContainer`, `m_CellSize`, `m_MaxRecentCount`, `m_RecentPrefsKey`, `m_AutoBuildOnEnable`
- **最短示例**：`picker.TargetInput = chatInput; picker.Rebuild();`

### 15. `ZMGuideMask`
- **继承**：`MaskableGraphic, ICanvasRaycastFilter, IZMTickable`
- **性能标签**：`[0-GC]` `[1-DrawCall SDF]` `[按需 Tick]`
- **枚举**：`ZMGuideShape { RoundedRect = 0, Circle = 1 }`
- **核心公开 API**：`Shape`, `HoleCenter`, `HoleSize`, `CornerRadius`, `Feather`, `FocusOn(RectTransform target, Vector2 padding, float cornerRadius = 12f, float duration = 0.25f, ZMGuideShape shape = ZMGuideShape.RoundedRect)`, `SetHoleImmediate(Vector2 center, Vector2 size, float radius = 12f, ZMGuideShape shape = ZMGuideShape.RoundedRect)`, `ShowMask()`, `HideMask()`, `IsLocalPointInsideCutout(Vector2 localPoint)`
- **底层 `[SerializeField]` 字段对照**：`m_Shape`, `m_HoleCenter`, `m_HoleSize`, `m_CornerRadius`, `m_Feather`
- **最短示例**：`guideMask.FocusOn(targetBtnRect, new Vector2(14f, 10f), 14f, 0.25f);`

### 16. `ZMRedDot`
- **继承**：`MonoBehaviour`
- **性能标签**：`[0-GC]` `[前缀树事件驱动]`
- **枚举**：`ZMRedDotDisplayMode { DotOnly = 0, Number = 1, NewBadge = 2 }`
- **核心公开 API**：`RedDotPath`, `DisplayMode`, `CurrentCount`, `ConfigureVisuals(GameObject visualRoot, ZMText countText)`
- **底层 `[SerializeField]` 字段对照**：`m_RedDotPath`, `m_DisplayMode`, `m_MaxDisplayCount`, `m_VisualRoot`, `m_CountText`
- **最短示例**：`bagDot.RedDotPath = "Main/Bag"; ZMUIKitServices.RedDots.AddCount("Main/Bag/Equip", 5);`

### 17. `ZMSafeArea`
- **继承**：`UIBehaviour`
- **性能标签**：`[0-Update]` `[防嵌套双重缩进]`
- **核心公开 API**：`SkipIfParentAdapted`, `IsSkippedByParent`, `MaxAspectRatio`, `IsParentAlreadyAdapted()`, `ApplySafeArea(bool force = false)`, `static void ComputeNormalizedAnchors(...)`
- **底层 `[SerializeField]` 字段对照**：`m_ConformLeft`, `m_ConformRight`, `m_ConformTop`, `m_ConformBottom`, `m_SkipIfParentAdapted`, `m_MaxAspectRatio`
- **最短示例**：`safeArea.MaxAspectRatio = 16f / 9f; safeArea.ApplySafeArea(force: true);`

### 18. `ZMTooltip` & `ZMTooltipTrigger`
- **继承**：`MonoBehaviour, IZMTickable`（`ZMTooltipTrigger` 另实现 Pointer 接口）
- **性能标签**：`[独立 Sub-Canvas]` `[0-Overdraw 遮罩]` `[按需 Tick]`
- **枚举**：`ZMTooltipPlacement { Top = 0, Bottom = 1, Left = 2, Right = 3 }`、`ZMTooltipTriggerMode { Click = 0, LongPress = 1, Hover = 2 }`
- **核心公开 API**：
  - `ZMTooltip`：`DefaultSubCanvasSortingOrder = 29000`, `ActiveInstance`, `DefaultFont`, `IsShowing`, `LastResolvedPlacement`, `static ZMTooltip Show(RectTransform target, string title, string body, ZMTooltipPlacement preferred = ZMTooltipPlacement.Top, bool instant = false)`, `static void Hide()`, `ShowTooltip(...)`, `HideTooltip()`, `static ZMTooltipLayoutResult ComputePlacement(...)`
  - `ZMTooltipTrigger`：`Title`, `Body`, `PreferredPlacement`, `TriggerMode`, `LongPressDelay`, `CustomTooltip`, `TriggerShow(bool instant = false)`, `TriggerHide()`
- **底层 `[SerializeField]` 字段对照**：
  - `ZMTooltip`：`m_PanelRect`, `m_TitleText`, `m_BodyText`, `m_Arrow`, `m_CanvasGroup`, `m_DismissBackdrop`, `m_MaxSize`, `m_Padding`, `m_TargetGap`, `m_ScreenPadding`, `m_ArrowEdgeMargin`, `m_PopDuration`, `m_PopStartScale`, `m_CloseOnOutsideClick`
  - `ZMTooltipTrigger`：`m_Title`, `m_Body`, `m_PreferredPlacement`, `m_TriggerMode`, `m_LongPressDelay`, `m_CustomTooltip`

### 19. `ZMToast`
- **继承**：`MonoBehaviour, IZMTickable`
- **性能标签**：`[0-GC]` `[独立 Sub-Canvas]` `[按需 Tick]`
- **枚举**：`ZMToastTone { Info = 0, Success = 1, Warning = 2, Error = 3 }`
- **核心公开 API**：`DefaultSubCanvasSortingOrder = 29500`, `ActiveInstance`, `DefaultFont`, `ActiveCount`, `PooledCount`, `DeduplicateMerge`, `MaxVisibleCount`, `BaseAnchorY`, `FontAsset`, `static ZMToast Show(string message, ZMToastTone tone = ZMToastTone.Info, float duration = 1.6f)`, `static void ClearAll()`, `ShowToast(...)`, `ClearActiveToasts()`, `GetActiveMergeCount(int index)`, `GetActiveRawMessage(int index)`
- **底层 `[SerializeField]` 字段对照**：`m_DeduplicateMerge`, `m_MaxVisibleCount`, `m_DefaultDuration`, `m_FadeOutDuration`, `m_BaseAnchorY`, `m_StackSpacing`, `m_StackLerpSpeed`, `m_MergePulseScale`, `m_MaxWidth`, `m_FontAsset`

### 20. `ZMRichTextLink`
- **继承**：`MonoBehaviour, IPointerClickHandler`
- **性能标签**：`[0-Update]`
- **核心公开 API**：`RichTextLinkEvent OnLinkClicked` (`UnityEvent<string, string>`), `TargetText`, `ClickCooldown`, `SoundMode`, `SoundKey`, `TryHandleClickAtScreenPosition(Vector2 screenPosition, Camera eventCamera)`
- **底层 `[SerializeField]` 字段对照**：`m_TargetText`, `m_ClickCooldown`, `m_SoundMode`, `m_SoundKey`, `m_OnLinkClicked`

### 21. `ZMEmptyRaycast` & `ZMNavigationGroup`
- **`ZMEmptyRaycast`**（继承 `MaskableGraphic`，`[0-顶点 0-Overdraw]`）：清空 `OnPopulateMesh`，仅参与 `GraphicRaycaster` 命中检测，直接配合原生 `raycastPadding`。
- **`ZMNavigationGroup`**（继承 `MonoBehaviour, IZMTickable`，`[按需 Tick]`）：
  - API：`DefaultSelectable`, `LastFocusedObject`, `static TopGroup`, `static StackDepth`, `PushGroup()`, `PopGroup()`, `RestoreOrFocusDefault()`
  - `[SerializeField]`：`m_DefaultSelectable`, `m_AutoPushOnEnable`, `m_RecoverLostFocus`, `m_AutoScrollSelectedIntoView`

---

## 二、7 个微内核与协同作用域模块（`ZM.UIKit.Core` / `ZM.UIKit.SPI` / `ZM.UIKit.Synergy`）

| 模块 | 命名空间 | 核心职责与公开 API |
| --- | --- | --- |
| **`ZMUITickManager`** | `ZM.UIKit.Core` | 全局单实例按需调度器：`Register(IZMTickable)`, `Unregister(IZMTickable)`, `ActiveCount`, `TickManual(dt, udt)`。空闲自动 `enabled = false`。 |
| **`ZMMaterialPool`** | `ZM.UIKit.Core` | SDF 材质与 `ZMText` 四档描边/阴影哈希池：`AcquireDefaultSdf`, `Acquire`, `Release`, `AcquireTmpEffect`, `ReleaseTmpEffect`, `ResetTmpFontDefaultMaterial`, `CachedMaterialCount`, `CachedTmpEffectMaterialCount`。 |
| **`ZMVertexPool`** | `ZM.UIKit.Core` | `OnPopulateMesh` 0-GC 顶点列表池：`Rent(minCapacity)`, `Return(list)`, `RentScope(out list, minCapacity)`。 |
| **`ZMVertexChannelPacker`** | `ZM.UIKit.Core` | SDF 参数打包至 `TexCoord1~3` 与 Canvas 通道守护：`EnsureCanvasChannels(Canvas)`, `EnsureAllAncestorCanvasChannels(Component)`, `SyncSubCanvasWithHost`, `ResolveCanvasCamera`。 |
| **`ZMZeroGcFormatter`** | `ZM.UIKit.Core` | 0-GC 字符缓冲格式化：`WriteInt`, `WriteFloat`, `WriteCountdown`, `WriteAbbreviated`（枚举 `ZMTimeFormat`, `ZMAbbrevLocale`）。 |
| **`ZMEmojiService` / `ZMEmojiPreprocessor` / `ZMArabicPreprocessor`** | `ZM.UIKit.Core` | 全彩 Emoji 预处理（`GetDefaultSpriteAsset`, `SetDefaultSpriteAsset`, `CountUnits`, `SafeTruncate`, 旗帜过滤）与纯 C# 阿语四态连字 + BiDi（`Process`, `ContainsArabic`）。 |
| **`ZMWindowVisibilityScope` & `ZMWindowAssetScope` & `ZMRedDotTree`** | `ZM.UIKit.SPI` / `Synergy` / `Core` | `NotifyVisibilityChanged(bool, ZMVisibilityReason)` 伪隐藏休眠；`TrackHandle` / `ReleaseAllHandles` 句柄托管；`SetCount` / `AddCount` / `GetCount` / `Clear` / `Subscribe` 前缀树冒泡。 |

---

## 三、4 大可插拔 SPI 协议（`namespace ZM.UIKit.SPI`，入口 `ZMUIKitServices`）

| SPI 接口 | 注册入口 | 默认实现 | 核心方法 |
| --- | --- | --- | --- |
| `IUIAssetProvider` | `ZMUIKitServices.RegisterAssetProvider` | `DefaultResourcesAssetProvider` | `LoadSync<T>(key)`, `LoadAsync<T>(key, onCompleted, ct)`, `Release(in UIAssetHandle)`（含 `UIAssetHandle<T>` 值类型句柄与 `ZM.UIKit.UniTask` 扩展） |
| `IUIAudioPlayer` | `ZMUIKitServices.RegisterAudioPlayer` | `DefaultAudioPlayer` | `PlayUISound(key, volumeScale)`, `PlayDefaultSound(ZMUIControlSoundKind, volumeScale)`, `Stop(handle)` |
| `IUILocalizationBridge` | `ZMUIKitServices.RegisterLocalizationBridge` | `DefaultDictionaryLocalizationBridge` | `CurrentLanguageCode`, `IsRightToLeft`, `GlobalFontScale`, `OnLanguageChanged`, `TryGetString(key, out text)`, `GetFontAssetKey(styleTag)` |
| `IUITweenDriver` | `ZMUIKitServices.RegisterTweenDriver` | `DefaultCurveTweenDriver` | `AnimateScale`, `AnimateAnchoredPosition`, `AnimateFloat`, `Kill(ZMTweenHandle)`, `KillByTarget(object)` |

---

## 四、`ZMUIFactory` 成品控件工厂（`namespace ZM.UIKit.Components`）

一行代码零反射构建 22 种成品控件（0 空引用、纯展示自动 `raycastTarget = false`、自动开启 `TexCoord1|2|3`）：
- 画布保障：`EnsureCanvas(Transform preferredParent = null, Vector2? referenceResolution = null)`、`ResolveFont(TMP_FontAsset explicitFont = null)`、`DefaultFont`
- 22 个工厂方法：`CreateText`, `CreateImage`, `CreateRawImage`, `CreateButton`, `CreateEmojiButton`, `CreateInput`, `CreateToggle`, `CreateDropdown`, `CreateSlider`, `CreateProgressBar`, `CreateEmptyRaycast`, `CreateTabGroup`, `CreateLoopScrollView`, `CreateMarquee`, `CreatePolygonImage`, `CreateEmojiPicker`, `CreateGuideMask`, `CreateRedDot`, `CreateSafeArea`, `CreateTooltip`, `CreateToast`, `CreateNavigationGroup`

---

## 五、`ZMUIKitAgentCLI` 无头工具链（`namespace ZM.UIKit.Editor.AI`）

| 方法 | Batchmode CLI 入口与参数 | 返回 DTO |
| --- | --- | --- |
| `CompileBlueprint` | `-executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.CompileBlueprint -zmuikitBlueprint <json> -zmuikitOutPrefab <Assets/...prefab> [-zmuikitResult <json>]` | `ZMUIBlueprintCompileResult` |
| `AuditAsset` | `-executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.AuditAsset -zmuikitAudit <prefab/scene> [-zmuikitReport <json>]` | `ZMUIAuditReport`（含 `ZMUIPrefabLinter` + `ZMCanvasBatchAnalyzer` + 冗余射线 + SDF 通道 + `fixHint`） |
| `RenderPreview` | `-executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.RenderPreview -zmuikitPreview <prefab/scene> -zmuikitPng <pngPath> [-width 1920 -height 1080] [-zmuikitResult <json>]` | `ZMUIRenderPreviewReport` |

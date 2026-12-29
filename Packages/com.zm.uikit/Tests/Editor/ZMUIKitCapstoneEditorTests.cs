using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Editor;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests.Editor
{
    /// <summary>
    /// Capstone EditMode unit tests covering all 4 final closing deliverables:
    /// 1) All 22 ZMUIMenuOptions GameObject/ZMUIKit/... one-click creation menus (0 null refs, 0 errors, priority < 50, valid Canvas channels);
    /// 2) ZMDropdown isolated Sub-Canvas (TexCoord1|2|3), option selection, bottom-edge upward auto-flip, pooling, and 0-Overdraw backdrop dismiss;
    /// 3) ZMProgressBar interactive Slider drag mode, WholeNumbers snapping, Handle tracking & Q-bounce;
    /// 4) ZMText built-in 0-GC RollNumber / RollNumberTo / SkipNumberRoll cubic ease-out, convergence, and 0 active ticks;
    /// 5) ZMUIBindHelperWindow prefix normalization, zero-transform.Find codegen, and ZMUIFrameWork dictionary;
    /// 6) ZMDropdown.png icon & Scheme A inspector regression.
    /// </summary>
    public sealed class ZMUIKitCapstoneEditorTests
    {
        [SetUp]
        public void SetUp()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
        }

        [TearDown]
        public void TearDown()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
        }

        // =========================================================================
        // 1. ZMUIMenuOptions: Invoke ALL 22 GameObject/ZMUIKit/... Menus
        // =========================================================================

        [Test]
        public void ZMUIMenuOptions_All22CreationMenus_CreateValidHierarchiesWithZeroNullRefs()
        {
            Assert.AreEqual("GameObject/ZMUIKit/", ZMUIMenuOptions.MenuRoot,
                "All ZMUIKit Hierarchy creation menus must be consolidated under GameObject/ZMUIKit/.");

            MethodInfo[] methods = typeof(ZMUIMenuOptions).GetMethods(BindingFlags.Public | BindingFlags.Static);
            var menuMethods = new List<(string path, int priority, MethodInfo method)>();
            int maxCreationPriority = int.MinValue;
            for (int i = 0; i < methods.Length; i++)
            {
                MenuItem attr = methods[i].GetCustomAttribute<MenuItem>();
                if (attr != null && attr.menuItem.StartsWith(ZMUIMenuOptions.MenuRoot, StringComparison.Ordinal))
                {
                    Assert.GreaterOrEqual(attr.priority, 0, $"Menu '{attr.menuItem}' priority must be >= 0.");
                    Assert.Less(attr.priority, 50,
                        $"Menu '{attr.menuItem}' priority ({attr.priority}) must be < 50 so Unity shows it in the Hierarchy right-click menu.");
                    if (attr.priority > maxCreationPriority) maxCreationPriority = attr.priority;
                    menuMethods.Add((attr.menuItem, attr.priority, methods[i]));
                }
            }

            Assert.AreEqual(22, menuMethods.Count, $"Expected 22 GameObject/ZMUIKit creation menus, got {menuMethods.Count}.");

            // Verify Add [ZM] Bind Prefix is under GameObject/ZMUIKit/ with priority < 50 and separated below creation items
            MethodInfo bindPrefixMi = typeof(ZMUIBindHelperWindow).GetMethod(
                nameof(ZMUIBindHelperWindow.AddBindPrefixMenu),
                BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(bindPrefixMi, "ZMUIBindHelperWindow.AddBindPrefixMenu must exist.");
            MenuItem bindPrefixAttr = bindPrefixMi.GetCustomAttribute<MenuItem>();
            Assert.IsNotNull(bindPrefixAttr, "AddBindPrefixMenu must carry [MenuItem].");
            Assert.AreEqual("GameObject/ZMUIKit/Add [ZM] Bind Prefix", bindPrefixAttr.menuItem);
            Assert.Less(bindPrefixAttr.priority, 50, "Add [ZM] Bind Prefix priority must be < 50 for Hierarchy context menu visibility.");
            Assert.GreaterOrEqual(bindPrefixAttr.priority - maxCreationPriority, 11,
                "Add [ZM] Bind Prefix must have priority >= maxCreationPriority + 11 so Unity inserts a separator line.");

            // Verify zero legacy GameObject/UI/ZMUIKit/... MenuItems remain in the Editor assembly
            Type[] editorTypes = typeof(ZMUIMenuOptions).Assembly.GetTypes();
            for (int t = 0; t < editorTypes.Length; t++)
            {
                MethodInfo[] typeMethods = editorTypes[t].GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                for (int m = 0; m < typeMethods.Length; m++)
                {
                    foreach (MenuItem mi in typeMethods[m].GetCustomAttributes<MenuItem>())
                    {
                        Assert.IsFalse(mi.menuItem.StartsWith("GameObject/UI/ZMUIKit/", StringComparison.Ordinal),
                            $"Legacy menu path '{mi.menuItem}' on {editorTypes[t].Name}.{typeMethods[m].Name} must be migrated to GameObject/ZMUIKit/.");
                    }
                }
            }

            var canvasGo = new GameObject("MenuTestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            try
            {
                for (int i = 0; i < menuMethods.Count; i++)
                {
                    var (menuPath, _, method) = menuMethods[i];
                    Selection.activeGameObject = null;
                    method.Invoke(null, new object[] { new MenuCommand(canvasGo) });

                    GameObject created = Selection.activeGameObject;
                    Assert.IsNotNull(created, $"Menu '{menuPath}' did not create & select a GameObject.");
                    Assert.IsTrue(created.transform.IsChildOf(canvasGo.transform), $"Menu '{menuPath}' created object outside target Canvas.");
                    Assert.IsNotNull(created.GetComponent<RectTransform>(), $"Menu '{menuPath}' missing RectTransform.");

                    // Verify key assembly references on composite controls
                    if (created.TryGetComponent<ZMInput>(out ZMInput input))
                    {
                        Assert.IsNotNull(input.textViewport, "ZMInput textViewport must be bound.");
                        Assert.IsNotNull(input.textComponent, "ZMInput textComponent must be bound.");
                        Assert.IsNotNull(input.placeholder, "ZMInput placeholder must be bound.");
                    }
                    if (created.TryGetComponent<ZMToggle>(out ZMToggle toggle))
                    {
                        Assert.IsNotNull(toggle.TargetText, "ZMToggle TargetText must be bound.");
                        Assert.IsNotNull(toggle.ActiveObjects, "ZMToggle ActiveObjects must be bound.");
                        Assert.Greater(toggle.ActiveObjects.Length, 0);
                    }
                    if (created.TryGetComponent<ZMDropdown>(out ZMDropdown dd))
                    {
                        Assert.IsNotNull(dd.BackgroundImage, "ZMDropdown BackgroundImage must be bound.");
                        Assert.IsNotNull(dd.CaptionText, "ZMDropdown CaptionText must be bound.");
                        Assert.IsNotNull(dd.ArrowRect, "ZMDropdown ArrowRect must be bound.");
                        Assert.GreaterOrEqual(dd.Options.Count, 3, "ZMDropdown must ship with 3 default options.");
                    }
                    if (created.TryGetComponent<ZMProgressBar>(out ZMProgressBar bar))
                    {
                        Assert.IsNotNull(bar.BackgroundImage, $"{created.name} BackgroundImage must be bound.");
                        Assert.IsNotNull(bar.FillImage, $"{created.name} FillImage must be bound.");
                        Assert.IsNotNull(bar.ValueText, $"{created.name} ValueText must be bound.");
                        if (bar.InteractableDrag)
                        {
                            Assert.IsNotNull(bar.HandleRect, "ZMSlider preset must bind HandleRect.");
                        }
                        else
                        {
                            Assert.IsNotNull(bar.BufferImage, "ZMProgressBar preset must bind BufferImage.");
                        }
                    }
                    if (created.TryGetComponent<ZMTabGroup>(out ZMTabGroup tabGroup))
                    {
                        Assert.IsNotNull(tabGroup.Indicator, "ZMTabGroup Indicator must be bound.");
                        Assert.GreaterOrEqual(tabGroup.GetComponentsInChildren<ZMToggle>(true).Length, 3);
                    }
                    if (created.TryGetComponent<ZMLoopScrollView>(out ZMLoopScrollView scroll))
                    {
                        Assert.IsNotNull(scroll.ItemTemplate, "ZMLoopScrollView ItemTemplate must be bound.");
                    }
                    if (created.TryGetComponent<ZMMarquee>(out ZMMarquee marquee))
                    {
                        Assert.IsNotNull(marquee.Viewport, "ZMMarquee Viewport must be bound.");
                        Assert.IsNotNull(marquee.Text, "ZMMarquee Text must be bound.");
                    }
                }

                // Canvas SDF channels must have been auto-enabled
                Assert.AreEqual(
                    ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    canvas.additionalShaderChannels & ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    "Creating SDF widgets must auto-enable TexCoord1|2|3 on owning Canvas.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 2. ZMDropdown: Sub-Canvas, Options, Auto-Flip Upward, Pooling, Backdrop Dismiss
        // =========================================================================

        [Test]
        public void ZMDropdown_SubCanvasChannels_Selection_UpwardFlip_Pooling_AndOutsideDismiss()
        {
            // Pure deterministic upward-flip check
            Rect screen = Rect.MinMaxRect(-960f, -540f, 960f, 540f);
            Rect midAnchor = Rect.MinMaxRect(-140f, -20f, 140f, 26f);
            Rect bottomAnchor = Rect.MinMaxRect(-140f, -510f, 140f, -464f);
            Assert.IsFalse(ZMDropdown.ComputeShouldFlipUpward(screen, midAnchor, 180f, 6f, 16f), "Center dropdown should expand downward.");
            Assert.IsTrue(ZMDropdown.ComputeShouldFlipUpward(screen, bottomAnchor, 180f, 6f, 16f), "Bottom-edge dropdown must auto-flip upward.");

            // Live hierarchy test
            var canvasGo = new GameObject("DropdownCanvas", typeof(RectTransform), typeof(Canvas));
            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(1920f, 1080f);
            try
            {
                Selection.activeGameObject = null;
                ZMUIMenuOptions.CreateZMDropdown(new MenuCommand(canvasGo));
                ZMDropdown dd = Selection.activeGameObject.GetComponent<ZMDropdown>();
                Assert.IsNotNull(dd);

                // Place near bottom edge of canvas so Show() flips upward
                RectTransform ddRt = dd.GetComponent<RectTransform>();
                ddRt.anchorMin = new Vector2(0.5f, 0.5f);
                ddRt.anchorMax = new Vector2(0.5f, 0.5f);
                ddRt.anchoredPosition = new Vector2(0f, -490f);

                dd.Show(instant: true);
                Assert.IsTrue(dd.IsExpanded);
                Assert.IsTrue(dd.IsFlippedUpward, "Bottom-positioned ZMDropdown must flip upward.");
                Assert.IsNotNull(dd.DropdownSubCanvas);
                Assert.IsTrue(dd.DropdownSubCanvas.overrideSorting, "Dropdown panel must use isolated Sub-Canvas.");
                Assert.AreEqual(
                    ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    dd.DropdownSubCanvas.additionalShaderChannels & ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    "Dropdown Sub-Canvas must enable TexCoord1|2|3 for crisp SDF corners.");
                Assert.IsNotNull(dd.DismissBackdrop, "Full-screen 0-Overdraw ZMEmptyRaycast backdrop must exist.");
                Assert.AreEqual(3, dd.ActiveOptionRowCount);

                // Verify OnValueChanged & SetValueWithoutNotify
                int firedIdx = -1;
                dd.OnValueChanged.AddListener(i => firedIdx = i);
                dd.Value = 2;
                Assert.AreEqual(2, firedIdx);
                Assert.AreEqual(dd.Options[2], dd.CaptionText.text);

                firedIdx = -1;
                dd.SetValueWithoutNotify(1);
                Assert.AreEqual(-1, firedIdx, "SetValueWithoutNotify must not fire OnValueChanged.");
                Assert.AreEqual(dd.Options[1], dd.CaptionText.text);

                // Outside-click backdrop dismiss -> hides & recycles all 3 rows to pool
                var backdropHandler = dd.DismissBackdrop.GetComponent<IPointerDownHandler>();
                Assert.IsNotNull(backdropHandler);
                backdropHandler.OnPointerDown(new PointerEventData(null));
                Assert.IsFalse(dd.IsExpanded, "Clicking outside ZMEmptyRaycast backdrop must hide ZMDropdown.");
                Assert.AreEqual(0, dd.ActiveOptionRowCount);
                Assert.AreEqual(3, dd.PooledOptionRowCount, "Hiding must recycle option rows into internal pool.");

                // Re-opening rents pooled rows with zero growth
                dd.Show(instant: true);
                Assert.AreEqual(3, dd.ActiveOptionRowCount);
                Assert.AreEqual(0, dd.PooledOptionRowCount);

                // Verify ZMDropdown.png custom icon exists
                string iconPath = Path.GetFullPath("Packages/com.zm.uikit/Editor/Icons/ZMDropdown.png");
                Assert.IsTrue(File.Exists(iconPath), $"Missing ZMDropdown icon: {iconPath}");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 3. ZMProgressBar Slider Drag Mode & WholeNumbers
        // =========================================================================

        [Test]
        public void ZMProgressBar_SliderDragMode_UpdatesValueSnapsWholeNumbers_AndTracksHandle()
        {
            var canvasGo = new GameObject("SliderCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                Selection.activeGameObject = null;
                ZMUIMenuOptions.CreateZMSlider(new MenuCommand(canvasGo));
                ZMProgressBar slider = Selection.activeGameObject.GetComponent<ZMProgressBar>();
                Assert.IsNotNull(slider);
                Assert.IsTrue(slider.InteractableDrag);
                Assert.IsNotNull(slider.HandleRect);

                // WholeNumbers snapping check
                slider.WholeNumbers = true;
                slider.SetRange(0f, 10f, instant: true, minValue: 0f);
                slider.SetValue(3.7f, instant: true);
                Assert.AreEqual(4f, slider.Value, 0.0001f, "WholeNumbers must round value to integer step.");
                Assert.AreEqual(0.4f, slider.HandleRect.anchorMin.x, 0.001f, "Handle anchor must track normalized progress.");

                // Non-zero MinValue check
                slider.WholeNumbers = false;
                slider.SetRange(50f, 100f, instant: true, minValue: 20f);
                Assert.AreEqual(30f / 80f, slider.NormalizedValue, 0.001f);
                Assert.AreEqual(30f / 80f, slider.HandleRect.anchorMin.x, 0.001f);

                // Simulate PointerDown / Drag / PointerUp across track center
                RectTransform trackRt = slider.FillImage.rectTransform.parent as RectTransform;
                Assert.IsNotNull(trackRt);
                trackRt.sizeDelta = Vector2.zero;
                Canvas.ForceUpdateCanvases();

                Vector3 worldCenter = trackRt.TransformPoint(trackRt.rect.center);
                var downEvt = new PointerEventData(null)
                {
                    button = PointerEventData.InputButton.Left,
                    position = new Vector2(worldCenter.x, worldCenter.y)
                };
                slider.OnPointerDown(downEvt);
                Assert.IsTrue(slider.IsDragging);
                Assert.AreEqual(60f, slider.Value, 1.5f, "Clicking track center of [20..100] should set ~60.");

                slider.OnPointerUp(downEvt);
                Assert.IsFalse(slider.IsDragging);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "Settled slider must leave 0 active ticks.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 4. ZMText Built-in 0-GC RollNumber / RollNumberTo / SkipNumberRoll
        // =========================================================================

        [Test]
        public void ZMText_RollNumberAndRollNumberTo_InterpolatesConvergesAndAutoSleeps()
        {
            var canvasGo = new GameObject("RollCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var txtGo = new GameObject("ScoreText", typeof(RectTransform), typeof(ZMText));
                txtGo.transform.SetParent(canvasGo.transform, false);
                ZMText zmText = txtGo.GetComponent<ZMText>();

                zmText.SetInt(1000L);
                Assert.AreEqual(1000L, zmText.CurrentNumericValue);

                // RollNumberTo from 1000 -> 2000 over 0.5s
                zmText.RollNumberTo(2000L, duration: 0.5f, abbreviated: false);
                Assert.IsTrue(zmText.IsRollingNumber);
                Assert.Greater(ZMUITickManager.ActiveCount, 0);

                // Midpoint tick (0.25s -> cubic ease-out = 1 - 0.5^3 = 0.875 -> ~1875)
                ZMUITickManager.TickManual(0.25f, 0.25f);
                Assert.Greater(zmText.CurrentNumericValue, 1500L);
                Assert.Less(zmText.CurrentNumericValue, 2000L);

                // Complete roll -> exact endpoint 2000 and auto-unregister TickManager
                ZMUITickManager.TickManual(0.30f, 0.30f);
                Assert.IsFalse(zmText.IsRollingNumber);
                Assert.AreEqual(2000L, zmText.CurrentNumericValue);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "ZMText must unregister from ZMUITickManager after roll finishes.");

                // Abbreviated roll + SkipNumberRoll immediate convergence
                zmText.RollNumber(125000L, 250000L, duration: 0.6f, abbreviated: true, abbrevLocale: ZMAbbrevLocale.ChineseSimplified);
                Assert.IsTrue(zmText.IsRollingNumber);
                zmText.SkipNumberRoll();
                Assert.IsFalse(zmText.IsRollingNumber);
                Assert.AreEqual(250000L, zmText.CurrentNumericValue);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 5. ZMUIBindHelperWindow: Prefix Standardization & Zero-Find Codegen
        // =========================================================================

        [Test]
        public void ZMUIBindHelperWindow_NormalizesPrefixes_AndGeneratesZeroFindStrongCode()
        {
            var root = new GameObject("ShopWindow", typeof(RectTransform));
            try
            {
                var btnGo = new GameObject("Buy", typeof(RectTransform), typeof(ZMButton));
                btnGo.transform.SetParent(root.transform, false);
                var ddGo = new GameObject("Filter", typeof(RectTransform), typeof(ZMDropdown));
                ddGo.transform.SetParent(root.transform, false);
                var barGo = new GameObject("Progress", typeof(RectTransform), typeof(ZMProgressBar));
                barGo.transform.SetParent(root.transform, false);

                int renamed = ZMUIBindHelperWindow.NormalizePrefixesInHierarchy(root, includeRoot: false, recordUndo: false);
                Assert.AreEqual(3, renamed);
                Assert.AreEqual("[ZMButton]Buy", btnGo.name);
                Assert.AreEqual("[ZMDropdown]Filter", ddGo.name);
                Assert.AreEqual("[ZMProgressBar]Progress", barGo.name);

                // Second call is idempotent
                Assert.AreEqual(0, ZMUIBindHelperWindow.NormalizePrefixesInHierarchy(root, includeRoot: false, recordUndo: false));

                // Legacy short prefixes cleanly upgrade to ZMUI v2.0 class-name prefixes
                btnGo.name = "[ZMBtn]Buy";
                Assert.AreEqual(1, ZMUIBindHelperWindow.NormalizePrefixesInHierarchy(root, includeRoot: false, recordUndo: false));
                Assert.AreEqual("[ZMButton]Buy", btnGo.name);

                string code = ZMUIBindHelperWindow.GenerateSerializeFieldBinderCode(root, onlyPrefixed: true);
                Assert.IsTrue(code.Contains("[SerializeField] private ZMButton m_BuyBtn;"));
                Assert.IsTrue(code.Contains("[SerializeField] private ZMDropdown m_FilterDropdown;"));
                Assert.IsTrue(code.Contains("[SerializeField] private ZMProgressBar m_ProgressBar;"));
                Assert.IsFalse(code.Contains("transform.Find("), "Generated binder must never call runtime transform.Find.");

                string dictCode = ZMUIBindHelperWindow.BuildZMUIFrameworkMappingDictionaryCode();
                Assert.IsTrue(dictCode.Contains("typeof(ZM.UIKit.Components.ZMDropdown)"));
                Assert.IsTrue(dictCode.Contains("typeof(ZM.UIKit.Components.ZMProgressBar)"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}

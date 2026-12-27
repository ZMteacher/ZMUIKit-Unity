using System;
using NUnit.Framework;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Editor.Tests
{
    public sealed class ZMUIKitV2Tests
    {
        // =========================================================================
        // 1. ZMArabicPreprocessor (Contextual Shaping, Lam-Alef, BiDi, Rich Text)
        // =========================================================================

        [Test]
        public void ZMArabicPreprocessor_ShapesContextualForms_AndMandatoryLamAlefLigatures()
        {
            var proc = new ZMArabicPreprocessor();

            // Mandatory Lam-Alef ligatures: لا (isolated \uFEFB), لأ (\uFEF7), لإ (\uFEF9), لآ (\uFEF5)
            string la = proc.Process("\u0644\u0627", isRightToLeft: true);
            Assert.AreEqual("\uFEFB", la, "Isolated Lam+Alef must form U+FEFB ligature.");

            string laHamza = proc.Process("\u0644\u0623", isRightToLeft: true);
            Assert.AreEqual("\uFEF7", laHamza, "Isolated Lam+AlefWithHamzaAbove must form U+FEF7 ligature.");

            string laHamzaBelow = proc.Process("\u0644\u0625", isRightToLeft: true);
            Assert.AreEqual("\uFEF9", laHamzaBelow, "Isolated Lam+AlefWithHamzaBelow must form U+FEF9 ligature.");

            string laMadda = proc.Process("\u0644\u0622", isRightToLeft: true);
            Assert.AreEqual("\uFEF5", laMadda, "Isolated Lam+AlefWithMadda must form U+FEF5 ligature.");

            // Contextual 4-form word "مرحبا" (Meem-Init, Reh-Final, Hah-Init, Beh-Medial, Alef-Final) -> reversed visually
            string marhaba = proc.Process("مرحبا", isRightToLeft: true);
            Assert.AreEqual(5, marhaba.Length);
            // Visual order is reversed: last logical char (Alef final \uFE8E) appears first visually, Meem initial (\uFEE3) appears last
            Assert.AreEqual('\uFE8E', marhaba[0], "Alef after Beh must take Final form U+FE8E at visual index 0.");
            Assert.AreEqual('\uFEE3', marhaba[4], "Meem before Reh must take Initial form U+FEE3 at visual last index.");

            // Mid-word connected Lam-Alef ligature U+FEFC (ﻼ) after dual-joining letter (س / ل)
            string[] connectedLamAlefWords = { "الإسلام", "السلام", "اللاعب" };
            for (int w = 0; w < connectedLamAlefWords.Length; w++)
            {
                string shapedWord = proc.Process(connectedLamAlefWords[w], isRightToLeft: true);
                Assert.IsTrue(shapedWord.IndexOf('\uFEFC') >= 0,
                    $"Word '{connectedLamAlefWords[w]}' must contain connected Lam-Alef U+FEFC (ﻼ), got: {shapedWord}");
                Assert.IsFalse(shapedWord.Contains("\uFE8E\uFEE0") || shapedWord.Contains("\uFEE0\uFE8E"),
                    $"Word '{connectedLamAlefWords[w]}' must NOT split Lam+Alef into separate medial Lam + final Alef: {shapedWord}");
            }
        }

        [Test]
        public void ZMArabicPreprocessor_PreservesLtrEnglishNumbersAndTmpRichTextTags()
        {
            var proc = new ZMArabicPreprocessor();
            string input = "رصيدك <color=#FFD700>+1250</color> VIP 8 <sprite index=5>";
            string output = proc.Process(input, isRightToLeft: true);

            // Rich text tags and sprite tags MUST stay intact and never reversed
            Assert.IsTrue(output.Contains("<color=#FFD700>"), $"Opening color tag corrupted: {output}");
            Assert.IsTrue(output.Contains("</color>"), $"Closing color tag corrupted: {output}");
            Assert.IsTrue(output.Contains("<sprite index=5>"), $"Sprite tag corrupted: {output}");

            // Embedded LTR numbers and English words MUST stay in readable LTR order
            Assert.IsTrue(output.Contains("+1250"), $"Numeric run +1250 was reversed: {output}");
            Assert.IsTrue(output.Contains("VIP 8"), $"English/number run 'VIP 8' was reversed: {output}");

            // Pure ASCII/English string must pass through untouched
            const string pureLtr = "Hello VIP 8 +1250 <sprite index=2>";
            Assert.AreEqual(pureLtr, proc.Process(pureLtr, isRightToLeft: true));
        }

        // =========================================================================
        // 2. ZMRedDotTree (0-GC Trie Bubbling, Clear, Subscribe, Subsystem Reset)
        // =========================================================================

        [Test]
        public void ZMRedDotTree_BubblesCountsUpHierarchy_AndNotifiesSubscribers()
        {
            ZMUIKitServices.ResetAll();
            ZMRedDotTree tree = ZMUIKitServices.RedDots;

            int observedBag = -1;
            int observedMain = -1;
            Action<int> bagCb = c => observedBag = c;
            Action<int> mainCb = c => observedMain = c;

            tree.Subscribe("Main/Bag", bagCb, notifyImmediately: true);
            tree.Subscribe("Main", mainCb, notifyImmediately: true);

            Assert.AreEqual(0, observedBag);
            Assert.AreEqual(0, observedMain);

            tree.SetCount("Main/Bag/Equip", 3);
            tree.SetCount("Main/Bag/Material", 5);
            Assert.AreEqual(3, tree.GetCount("Main/Bag/Equip"));
            Assert.AreEqual(5, tree.GetCount("Main/Bag/Material"));
            Assert.AreEqual(8, tree.GetCount("Main/Bag"));
            Assert.AreEqual(8, tree.GetCount("Main"));
            Assert.AreEqual(8, observedBag);
            Assert.AreEqual(8, observedMain);

            // AddCount increments leaf and bubbles delta
            tree.AddCount("Main/Bag/Equip", 10);
            Assert.AreEqual(18, tree.GetCount("Main/Bag"));
            Assert.AreEqual(18, observedBag);

            // Clear subtree zeros leaves and bubbles down to 0
            tree.Clear("Main/Bag");
            Assert.AreEqual(0, tree.GetCount("Main/Bag/Equip"));
            Assert.AreEqual(0, tree.GetCount("Main/Bag/Material"));
            Assert.AreEqual(0, tree.GetCount("Main/Bag"));
            Assert.AreEqual(0, tree.GetCount("Main"));
            Assert.AreEqual(0, observedMain);

            // Unsubscribe stops notifications
            tree.Unsubscribe("Main/Bag", bagCb);
            tree.SetCount("Main/Bag/Equip", 4);
            Assert.AreEqual(0, observedBag, "Unsubscribed callback must not fire.");
            Assert.AreEqual(4, observedMain);

            // SubsystemRegistration ResetAll clears state
            ZMUIKitServices.ResetAll();
            Assert.AreEqual(0, ZMUIKitServices.RedDots.GetCount("Main/Bag"));
        }

        // =========================================================================
        // 3. ZMGuideMask (Cutout Raycast Pass-Through vs Outside Blocking)
        // =========================================================================

        [Test]
        public void ZMGuideMask_CutoutReturnsFalseForPassThrough_OutsideReturnsTrueForBlock()
        {
            var canvasGo = new GameObject("GuideTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var maskGo = new GameObject("GuideMask", typeof(RectTransform), typeof(ZMGuideMask));
                maskGo.transform.SetParent(canvasGo.transform, false);
                RectTransform rt = maskGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(1920f, 1080f);

                ZMGuideMask mask = maskGo.GetComponent<ZMGuideMask>();

                // RoundedRect cutout centered at (100, 50), size 200x100 (X in [0..200], Y in [0..100]), radius 16
                mask.SetHoleImmediate(new Vector2(100f, 50f), new Vector2(200f, 100f), 16f, ZMGuideShape.RoundedRect);
                Assert.IsTrue(mask.IsLocalPointInsideCutout(new Vector2(100f, 50f)), "Center must be inside RoundedRect cutout.");
                Assert.IsTrue(mask.IsLocalPointInsideCutout(new Vector2(180f, 50f)), "Edge interior must be inside RoundedRect cutout.");
                Assert.IsFalse(mask.IsLocalPointInsideCutout(new Vector2(250f, 50f)), "Outside point must not be inside cutout.");
                Assert.IsFalse(mask.IsLocalPointInsideCutout(new Vector2(199f, 99f)), "Outside rounded corner fillet must not be inside cutout.");

                // Circle cutout centered at (0, 0), diameter 100 (radius 50)
                mask.SetHoleImmediate(Vector2.zero, new Vector2(100f, 100f), 0f, ZMGuideShape.Circle);
                Assert.IsTrue(mask.IsLocalPointInsideCutout(new Vector2(30f, 30f)), "(30,30) dist=42.4 <= 50 must be inside Circle cutout.");
                Assert.IsFalse(mask.IsLocalPointInsideCutout(new Vector2(40f, 40f)), "(40,40) dist=56.6 > 50 must be outside Circle cutout.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 4. ZMTextEditorGuard (Accidental Bottom MaterialEditor Edit Auto-Intercept)
        // =========================================================================

        [Test]
        public void ZMTextEditorGuard_InterceptsAccidentalDefaultMaterialOutline_CleansSharedFontAndTransfersToSelected()
        {
            var canvasGo = new GameObject("GuardCanvas", typeof(RectTransform), typeof(Canvas));
            Shader sdfShader = Shader.Find("TextMeshPro/Mobile/Distance Field") ?? Shader.Find("UI/Default");
            TMPro.TMP_FontAsset sharedFont = ScriptableObject.CreateInstance<TMPro.TMP_FontAsset>();
            Texture2D tex = new Texture2D(16, 16, TextureFormat.Alpha8, false);
            try
            {
                sharedFont.name = "GuardTestFont";
                var verField = typeof(TMPro.TMP_FontAsset).GetField("m_Version",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                verField?.SetValue(sharedFont, "1.1.0");
                sharedFont.faceInfo = new UnityEngine.TextCore.FaceInfo
                {
                    familyName = "GuardTestFont",
                    pointSize = 32,
                    scale = 1f,
                    lineHeight = 36f
                };
                sharedFont.atlasPopulationMode = TMPro.AtlasPopulationMode.Static;
                sharedFont.atlasTextures = new[] { tex };
                sharedFont.material = new Material(sdfShader) { name = "GuardTestFont_DefaultMat", mainTexture = tex };
                ZMMaterialPool.ResetTmpFontDefaultMaterial(sharedFont.material);
                sharedFont.ReadFontAssetDefinition();

                var goA = new GameObject("TextA", typeof(RectTransform), typeof(ZMText));
                goA.transform.SetParent(canvasGo.transform, false);
                ZMText textA = goA.GetComponent<ZMText>();
                textA.font = sharedFont;
                textA.fontSharedMaterial = sharedFont.material;

                var goB = new GameObject("TextB", typeof(RectTransform), typeof(ZMText));
                goB.transform.SetParent(canvasGo.transform, false);
                ZMText textB = goB.GetComponent<ZMText>();
                textB.font = sharedFont;
                textB.fontSharedMaterial = sharedFont.material;

                // Simulate user scrolling to bottom MaterialEditor and turning on red Outline on sharedFont.material
                sharedFont.material.EnableKeyword("OUTLINE_ON");
                if (sharedFont.material.HasProperty("_OutlineColor")) sharedFont.material.SetColor("_OutlineColor", Color.red);
                if (sharedFont.material.HasProperty("_OutlineWidth")) sharedFont.material.SetFloat("_OutlineWidth", 0.25f);

                bool intercepted = ZMTextEditorGuard.TryInterceptAccidentalDefaultMaterialEdit(textA);
                Assert.IsTrue(intercepted, "ZMTextEditorGuard must intercept accidental edits on shared font.material.");

                // Shared font default material & sibling TextB MUST be clean immediately
                Assert.IsFalse(sharedFont.material.IsKeywordEnabled("OUTLINE_ON"), "Shared font.material must be restored clean.");
                Assert.IsFalse(textB.fontSharedMaterial.IsKeywordEnabled("OUTLINE_ON"), "Sibling TextB must remain clean.");

                // Selected TextA must now own the transferred independent pooled outline
                Assert.IsTrue(textA.UseOutline, "TextA.UseOutline must be enabled automatically.");
                Assert.AreEqual(0.25f, textA.OutlineWidth, 0.001f);
                Assert.IsTrue(textA.fontSharedMaterial.IsKeywordEnabled("OUTLINE_ON"));
                Assert.AreNotSame(sharedFont.material, textA.fontSharedMaterial);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(sharedFont.material);
                Object.DestroyImmediate(sharedFont);
                Object.DestroyImmediate(tex);
                ZMMaterialPool.ClearAll();
            }
        }

        [Test]
        public void ZMFontAssetBaker_ArabicPresetIncludesFullBlocks_AndCalibratesCursiveOverlap()
        {
            var opts = FontTools.ZMFontBakeOptions.FromPreset(FontTools.ZMFontBakePreset.ArabicStaticSeamless);
            string chars = FontTools.ZMFontAssetBakerWindow.BuildPresetCharacterSet(opts);

            Assert.IsTrue(chars.IndexOf('\u0644') >= 0, "Must include standard Arabic Lam (U+0644).");
            Assert.IsTrue(chars.IndexOf('\uFEFB') >= 0, "Must include isolated Lam-Alef (U+FEFB).");
            Assert.IsTrue(chars.IndexOf('\uFEFC') >= 0, "Must include connected Lam-Alef (U+FEFC).");
            Assert.IsTrue(chars.IndexOf('A') >= 0 && chars.IndexOf('0') >= 0, "Must include basic Latin and digits.");
            Assert.Greater(opts.ArabicCursiveOverlapPx, 0f, "Arabic Seamless preset must enable cursive overlap calibration.");
        }
    }
}

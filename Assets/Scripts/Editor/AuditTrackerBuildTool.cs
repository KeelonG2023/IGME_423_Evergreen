using Evergreen.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Evergreen.EditorTools
{
    /// <summary>
    /// Tools > Evergreen > Build Audit Tracker: builds the "Audit Tracker" card in the HUD prefab's top row
    /// (where the Population pill used to be): a header with a countdown, and a row each for
    /// money and eco with value / target. No icon or progress bars. Pieces are copied from the other pills so it matches.
    /// Runs once automatically after scripts reload if the tracker is missing or is the old layout.
    /// After that, edit it in the prefab like anything else. Running it again rebuilds the card's contents.
    /// </summary>
    public static class AuditTrackerBuildTool
    {
        const string HudPath = "Assets/Prefabs/HUD.prefab";
        const float CardWidth = 250f;

        [InitializeOnLoadMethod]
        static void AutoBuildOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
                if (hud == null) return;
                var tracker = hud.GetComponentInChildren<AuditTracker>(true);
                if (tracker == null || tracker.transform.Find("Column/Money Row") == null || tracker.transform.Find("Icon") != null)
                    Build();
            };
        }

        [MenuItem("Tools/Evergreen/Build Audit Tracker")]
        public static void Build()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPath);
            try
            {
                Transform topRow = root.transform.Find("Top Row");
                if (topRow == null) { Debug.LogError("Build Audit Tracker: HUD has no 'Top Row'."); return; }

                Transform pill = topRow.Find("Audit Tracker");
                if (pill == null) pill = topRow.Find("Population");
                if (pill == null) { Debug.LogError("Build Audit Tracker: no Population/Audit Tracker pill in the top row."); return; }
                pill.name = "Audit Tracker";

                var hud = root.GetComponentInChildren<SimulationHUD>(true);
                if (hud != null)
                {
                    var so = new SerializedObject(hud);
                    so.FindProperty("population").objectReferenceValue = null;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (var meter in pill.GetComponents<MeterWidget>()) Object.DestroyImmediate(meter);
                foreach (var hover in pill.GetComponents<ResourceHoverTarget>()) Object.DestroyImmediate(hover);

                // Source pieces from the other pills.
                Image moneySprite = Find<Image>(topRow, "Money/Icon/Sprite");
                Image ecoSprite = Find<Image>(topRow, "Eco/Icon/Sprite");
                Transform barSource = topRow.Find("Happiness/Column/Bar");
                Text smallSource = Find<Text>(topRow, "Money/Column/Delta");
                Text bigSource = Find<Text>(topRow, "Money/Column/Value");
                if (barSource == null || smallSource == null || bigSource == null)
                {
                    Debug.LogError("Build Audit Tracker: couldn't find the Money/Happiness pill pieces to copy.");
                    return;
                }

                // Card size: wide enough for "$10,000 / $10,000" plus a bar; same height as the other pills.
                if (pill.TryGetComponent(out LayoutElement cardLayout))
                {
                    cardLayout.minWidth = cardLayout.preferredWidth = CardWidth;
                }
                if (pill.TryGetComponent(out HorizontalLayoutGroup cardRow))
                {
                    cardRow.padding = new RectOffset(18, 18, 10, 10);
                    cardRow.spacing = 12;
                }

                // No icon on this card: the text gets all the room.
                if (pill.Find("Icon") is Transform iconBox) Object.DestroyImmediate(iconBox.gameObject);

                // Rebuild the column.
                Transform column = pill.Find("Column");
                for (int i = column.childCount - 1; i >= 0; i--) Object.DestroyImmediate(column.GetChild(i).gameObject);
                var columnLayout = column.GetComponent<VerticalLayoutGroup>();
                columnLayout.spacing = 3;
                columnLayout.childAlignment = TextAnchor.MiddleLeft;
                columnLayout.childControlWidth = columnLayout.childControlHeight = true;
                columnLayout.childForceExpandWidth = true;
                columnLayout.childForceExpandHeight = false;

                // Header: "AUDIT 1/3 - YEAR 5" .......... "5 YRS"
                Transform headerRow = MakeRow(column, "Header Row", 18f, 6f);
                Text header = MakeText(headerRow, "Label", smallSource, 13, TextAnchor.MiddleLeft, ArcadePalette.TextMuted, "AUDIT 1/3  -  YEAR 5");
                header.GetComponent<LayoutElement>().flexibleWidth = 1f;
                Text countdown = MakeText(headerRow, "Countdown", smallSource, 14, TextAnchor.MiddleRight, ArcadePalette.Lime, "5 YRS");
                countdown.fontStyle = FontStyle.Bold;

                Text moneyText = MakeResourceRow(column, "Money Row", moneySprite, bigSource, barSource, ArcadePalette.Amber, "$1,000 / $2,000", out RectTransform moneyFill);
                Text ecoText = MakeResourceRow(column, "Eco Row", ecoSprite, bigSource, barSource, ArcadePalette.Coral, "0 / 40", out RectTransform ecoFill);

                var tracker = pill.GetComponent<AuditTracker>();
                if (tracker == null) tracker = pill.gameObject.AddComponent<AuditTracker>();
                var t = new SerializedObject(tracker);
                t.FindProperty("audits").objectReferenceValue = root.GetComponentInChildren<AuditScreen>(true);
                t.FindProperty("headerText").objectReferenceValue = header;
                t.FindProperty("countdownText").objectReferenceValue = countdown;
                t.FindProperty("moneyText").objectReferenceValue = moneyText;
                t.FindProperty("moneyFill").objectReferenceValue = moneyFill;
                t.FindProperty("ecoText").objectReferenceValue = ecoText;
                t.FindProperty("ecoFill").objectReferenceValue = ecoFill;
                t.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, HudPath);
                Debug.Log("Build Audit Tracker: rebuilt the Audit Tracker card in HUD.prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------- Pieces ----------

        static Text MakeResourceRow(Transform column, string name, Image iconSource, Text textSource, Transform barSource,
            Color fillColor, string sample, out RectTransform fill)
        {
            Transform row = MakeRow(column, name, 24f, 8f);

            var icon = NewChild(row, "Icon").gameObject.AddComponent<Image>();
            if (iconSource != null) { icon.sprite = iconSource.sprite; icon.color = iconSource.color; }
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconLayout = icon.gameObject.AddComponent<LayoutElement>();
            iconLayout.minWidth = iconLayout.preferredWidth = iconLayout.minHeight = iconLayout.preferredHeight = 20f;

            Text text = MakeText(row, "Value", textSource, 17, TextAnchor.MiddleLeft, Color.white, sample);
            var textLayout = text.GetComponent<LayoutElement>();
            textLayout.flexibleWidth = 1f;

            fill = null; // No progress bars.
            return text;
        }

        static Transform MakeRow(Transform parent, string name, float height, float spacing)
        {
            Transform row = NewChild(parent, name);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
            return row;
        }

        static Text MakeText(Transform parent, string name, Text style, int size, TextAnchor align, Color color, string sample)
        {
            Transform child = NewChild(parent, name);
            var text = child.gameObject.AddComponent<Text>();
            text.font = style.font;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = sample;
            child.gameObject.AddComponent<LayoutElement>();
            return text;
        }

        static Transform NewChild(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static T Find<T>(Transform from, string path) where T : Component
        {
            Transform t = from.Find(path);
            return t != null ? t.GetComponent<T>() : null;
        }
    }
}

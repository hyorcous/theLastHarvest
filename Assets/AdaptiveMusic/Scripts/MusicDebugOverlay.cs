using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AdaptiveMusic
{
    /// <summary>
    /// Ekranda adaptif müzik sisteminin anlık durumunu gösterir:
    /// bölge, çalan parça, ölçü/vuruş, bekleyen geçiş, kanal ve katman seviyeleri, geçiş geçmişi.
    /// F1 ile gizlenir/gösterilir.
    /// </summary>
    public class MusicDebugOverlay : MonoBehaviour
    {
        public AdaptiveMusicManager manager;
        public bool visible = true;
        public bool showZoneLabels = true;
        [Range(0.5f, 3f)] public float uiScale = 1f;
        public Vector3 labelOffset = new Vector3(0f, 0.2f, -6.5f);

        GUIStyle panel, title, text, small, zoneLabel;
        static readonly Color Accent = new Color(1f, 0.78f, 0.25f);
        static readonly Color BarBg = new Color(1f, 1f, 1f, 0.12f);

        void Awake()
        {
            if (manager == null) manager = GetComponent<AdaptiveMusicManager>();
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) visible = !visible;
#else
            if (Input.GetKeyDown(KeyCode.F1)) visible = !visible;
#endif
        }

        void EnsureStyles()
        {
            if (panel != null) return;
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.09f, 0.82f));
            bg.Apply();
            panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            panel.normal.background = bg;
            title = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, richText = true };
            title.normal.textColor = Accent;
            text = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, wordWrap = true };
            text.normal.textColor = Color.white;
            small = new GUIStyle(text) { fontSize = 11 };
            small.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
            zoneLabel = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            zoneLabel.normal.textColor = Color.white;
        }

        void OnGUI()
        {
            if (!visible || manager == null) return;
            EnsureStyles();

            float s = uiScale * Mathf.Max(1f, Screen.height / 1080f);
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

            if (showZoneLabels) DrawZoneLabels(s);
            DrawPanel();
            DrawHelp(s);

            GUI.matrix = oldMatrix;
        }

        // ------------------------------------------------------------------ ana panel
        void DrawPanel()
        {
            double dsp = AudioSettings.dspTime;
            GUILayout.BeginArea(new Rect(12, 12, 400, 900));
            GUILayout.BeginVertical(panel);

            GUILayout.Label("ADAPTİF MÜZİK  <size=11>(F1: gizle)</size>", title);

            var cur = manager.CurrentZone;
            var prev = manager.PreviousZone;
            GUILayout.Label($"Bölge: <b>{(cur != null ? cur.zoneName : "-")}</b>" +
                            (prev != null ? $"   <color=#aab>(önceki: {prev.zoneName})</color>" : ""), text);

            var deck = manager.AudibleDeck;
            if (deck != null && deck.IsPlaying)
            {
                var cue = deck.Cue;
                GUILayout.Label($"Çalan: <b>{cue.DisplayName}</b>  |  {cue.bpm:0} BPM  |  {cue.beatsPerBar}/4", text);
                if (deck.TryGetMusicalPosition(dsp, out int bar, out int beat, out float phase))
                {
                    GUILayout.Label($"Ölçü <b>{bar}</b>/{deck.TotalBars}   Vuruş <b>{beat}</b>", text);
                    DrawBeatBoxes(cue.beatsPerBar, beat, phase);
                }
            }
            else GUILayout.Label("Çalan: -", text);

            if (manager.HasPendingSwitch)
            {
                double left = manager.PendingSwitchDsp - dsp;
                if (left > 0)
                    GUILayout.Label($"<color=#ffc840><b>Bekleyen geçiş:</b> {left:0.00} sn sonra (ölçü başında)</color>", text);
            }

            var last = manager.LastTransition;
            if (last != null)
                GUILayout.Label("<b>Son geçiş:</b> " + last.Describe(), text);

            GUILayout.Space(6);
            GUILayout.Label("<b>Kanallar</b>", text);
            foreach (var d in manager.Decks) DrawDeck(d, dsp);

            GUILayout.Space(6);
            GUILayout.Label("<b>Geçiş kuralları</b>", text);
            foreach (var r in manager.transitions)
            {
                if (r == null || r.from == null || r.to == null) continue;
                string arrow = r.bothDirections ? "<->" : "->";
                GUILayout.Label($"{r.from.zoneName} {arrow} {r.to.zoneName} : {TransitionRecord.TypeName(r.type, r.syncPoint)}, {r.duration:0.##} sn", small);
            }

            if (manager.History.Count > 1)
            {
                GUILayout.Space(6);
                GUILayout.Label("<b>Geçmiş</b>", text);
                for (int i = manager.History.Count - 1; i >= 0; i--)
                {
                    var h = manager.History[i];
                    GUILayout.Label($"{h.time,6:0.0}s  {h.fromName} -> {h.toName}  ({TransitionRecord.TypeName(h.type, h.syncPoint)})", small);
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        void DrawBeatBoxes(int beats, int current, float phase)
        {
            var r = GUILayoutUtility.GetRect(beats * 30f, 18f, GUILayout.ExpandWidth(false));
            for (int i = 0; i < beats; i++)
            {
                var box = new Rect(r.x + i * 30f, r.y, 24f, 16f);
                bool on = i + 1 == current;
                float pulse = on ? Mathf.Lerp(1f, 0.45f, phase) : 0.15f;
                var c = i == 0 ? Accent : Color.white;   // 1. vuruş (ölçü başı) vurgulu
                Fill(box, new Color(c.r, c.g, c.b, pulse));
            }
        }

        void DrawDeck(MusicDeck d, double dsp)
        {
            string state;
            if (!d.IsPlaying) state = "<color=#778>boş</color>";
            else if (dsp < d.StartDsp) state = $"<color=#ffc840>planlandı ({d.StartDsp - dsp:0.00} sn)</color>";
            else if (d == manager.ActiveDeck) state = "<color=#7f7>AKTİF</color>";
            else if (manager.HasPendingSwitch && d == manager.PendingFromDeck) state = "<color=#ffc840>ölçü sonunda kesilecek</color>";
            else state = "<color=#f99>sönüyor</color>";

            string cueName = d.IsPlaying ? d.Cue.DisplayName : "";
            GUILayout.Label($"{d.Name}: {cueName}  {state}", small);
            if (!d.IsPlaying) return;

            DrawBar("seviye", d.Gain, Accent, 0);
            for (int i = 0; i < d.LayerCount; i++)
                if (d.Cue.LayerCount > 1)
                    DrawBar(d.Cue.GetLayerName(i), d.GetLayerGain(i), new Color(0.45f, 0.8f, 1f), 14);
        }

        void DrawBar(string label, float value, Color color, float indent)
        {
            var r = GUILayoutUtility.GetRect(360f, 14f);
            r.x += indent;
            var labelRect = new Rect(r.x, r.y - 1, 70, 16);
            GUI.Label(labelRect, label, small);
            var bar = new Rect(r.x + 72, r.y + 3, 200 - indent, 9);
            Fill(bar, BarBg);
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value), bar.height), color);
        }

        // ------------------------------------------------------------------ dünya etiketleri
        void DrawZoneLabels(float scale)
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var z in MusicZone.All)
            {
                if (z == null) continue;
                // Etiketi bölgenin kameraya yakın kenarına koy ki oyuncunun üstünü kapatmasın.
                Vector3 sp = cam.WorldToScreenPoint(z.transform.position + labelOffset);
                if (sp.z < 0) continue;
                float x = sp.x / scale, y = (Screen.height - sp.y) / scale;
                bool current = z == manager.CurrentZone;
                string t = (current ? "<color=#ffc840>" : "<color=#ffffffcc>") + z.zoneName + "</color>";
                if (z.cue != null) t += "\n<size=12>" + z.cue.DisplayName + "</size>";
                var rect = new Rect(x - 120, y - 25, 240, 50);
                var shadow = rect; shadow.x += 1.5f; shadow.y += 1.5f;
                var c = GUI.color;
                GUI.color = new Color(0, 0, 0, 0.7f);
                GUI.Label(shadow, StripColor(t), zoneLabel);
                GUI.color = c;
                GUI.Label(rect, t, zoneLabel);
            }
        }

        static string StripColor(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "<color=[^>]*>|</color>", "");

        void DrawHelp(float scale)
        {
            float w = Screen.width / scale, h = Screen.height / scale;
            GUI.Label(new Rect(w - 330, h - 30, 320, 24), "WASD / Ok tuşları: yürü   Shift: koş   F1: panel", small);
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

using FateRogue.Cards;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FateRogue.UI
{
    [RequireComponent(typeof(CardSlots), typeof(CardPlayController))]
    public sealed class DemoCardHud : MonoBehaviour
    {
        private static readonly Color Gold = new Color32(244, 207, 133, 255);
        private static readonly Color Mint = new Color32(129, 254, 222, 255);
        private static readonly Color Ink = new Color32(10, 24, 35, 255);
        private CardSlots slots;
        private CardPlayController play;
        private GUIStyle style;
        private int[] hand;
        private float[] lift;
        private int count;
        private int hover = -1;
        private int drag = -1;
        private float opened;
        private float impact = -10;
        private string damage;
        private Vector2 lastTarget;
        private Vector2 cursor;
        private float Scale => Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        private float Width => Screen.width / Scale;
        private float Height => Screen.height / Scale;
        private float Spread => 1 - Mathf.Pow(1 - Mathf.Clamp01((Time.unscaledTime - opened) / .24f), 3);

        private void Awake()
        {
            slots = GetComponent<CardSlots>();
            play = GetComponent<CardPlayController>();
            hand = new int[slots.Capacity];
            lift = new float[slots.Capacity];
        }

        private void OnDisable()
        {
            if (play)
                play.CancelFromHud();
            impact = -10;
        }

        internal bool Open()
        {
            count = 0;
            for (int i = 0; i < slots.Capacity; i++)
            {
                lift[i] = 0;
                if (slots.GetCard(i))
                    hand[count++] = i;
            }
            opened = Time.unscaledTime;
            return count > 0;
        }

        internal void Drag(int slot) => drag = slot;

        internal void Close()
        {
            drag = hover = -1;
            count = 0;
        }

        internal void Impact(float amount)
        {
            impact = Time.unscaledTime;
            damage = "−" + amount.ToString("0.##");
        }

        private Vector2 ScreenPoint(Vector2 point) => new Vector2(point.x, Screen.height - point.y) / Scale;

        private void Layout(int index, out Vector2 center, out float angle, out float size)
        {
            float offset = index - (count - 1) * .5f;
            float raised = lift[hand[index]];
            float gap = Mathf.Min(158, (Width - 250) / Mathf.Max(1, count - 1));
            float spread = Spread;
            center = new Vector2(Width / 2 + offset * Mathf.Lerp(42, gap, spread),
                Height - Mathf.Lerp(34, 162, spread) + Mathf.Abs(offset) * 15 - raised * 52);
            angle = Mathf.Clamp(offset * 12, -24, 24) * spread * (1 - raised);
            size = Mathf.Lerp(.22f, 1, spread) + raised * .16f;
        }

        internal int Hover(Vector2 pointer)
        {
            cursor = ScreenPoint(pointer);
            int next = -1;
            for (int i = count - 1; i >= 0; i--)
            {
                Layout(i, out Vector2 center, out float angle, out float size);
                Vector2 local = Quaternion.Euler(0, 0, -angle) * (cursor - center);
                if (Mathf.Abs(local.x) <= 85 * size && Mathf.Abs(local.y) <= 115 * size)
                {
                    next = hand[i];
                    if (next == hover)
                        break;
                }
            }
            hover = next;
            return hover;
        }

        private void LateUpdate()
        {
            if (!play.IsPlaying)
                return;
            if (Mouse.current != null)
                cursor = ScreenPoint(Mouse.current.position.ReadValue());
            for (int i = 0; i < count; i++)
            {
                int slot = hand[i];
                lift[slot] = Mathf.MoveTowards(lift[slot], slot == hover ? 1 : 0, Time.unscaledDeltaTime * 8);
            }
            if (play.HighlightedCollider && play.TargetCamera)
                lastTarget = ScreenPoint(play.TargetCamera.WorldToScreenPoint(play.HighlightedCollider.bounds.center));
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Scale <= 0)
                return;
            style ??= new GUIStyle(GUI.skin.label)
            {
                font = ChineseUiFont.Get(), alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(), clipping = TextClipping.Overflow
            };
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            try
            {
                if (play.IsPlaying)
                    DrawHand();
                else if (play.isActiveAndEnabled)
                    DrawDock();
                float t = (Time.unscaledTime - impact) / .52f;
                if (t < 1)
                {
                    Burst(lastTarget, t);
                    Label(lastTarget + Vector2.up * (60 + t * 40), damage, 34, Fade(Gold, 1 - t * t));
                }
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = color;
            }
        }

        private void DrawDock()
        {
            Vector2 p = new Vector2(Width / 2, Height - 39);
            float width = 106 + slots.Capacity * 42;
            Box(p, width, 50, Fade(Ink, .95f));
            Box(p + Vector2.up * 24, width, 1, Gold);
            Label(p + Vector2.left * (width / 2 - 46), "F   手牌", 17, Gold);
            for (int i = 0; i < slots.Capacity; i++)
            {
                Vector2 cell = p + Vector2.right * (112 - width / 2 + 42 * i);
                var card = slots.GetCard(i);
                Box(cell, 29, 38, card ? Gold : Fade(Color.white, .25f));
                Box(cell, 27, 36, Ink);
                if (card)
                    Label(cell, card.Damage.ToString("0.##"), 14, Gold);
            }
        }

        private void DrawHand()
        {
            Box(new Vector2(Width, Height) / 2, Width, Height, Fade(Ink, .36f * Spread));
            Vector2 header = new Vector2(Width / 2, 49);
            Box(header, 268, 44, Fade(Ink, .88f));
            Label(header, play.Releasing ? "星芒落下" : drag < 0 ? "时停中   ·   拖动卡牌" :
                play.HighlightedCollider ? "松开施放" : "拖至敌人身上", 19, Gold);
            Label(new Vector2(Width - 100, 49), "Esc   取消", 17, Color.white);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    int slot = hand[i];
                    if (slot == drag || (slot == hover) != (pass == 1))
                        continue;
                    Layout(i, out Vector2 center, out float angle, out float size);
                    Card(slot, center, angle, size * (drag < 0 ? 1 : .68f), slot == hover);
                }
            }
            if (drag < 0)
                return;

            bool valid = play.HighlightedCollider;
            float t = play.Releasing ? play.HighlightProgress : 0;
            Vector2 end = valid ? lastTarget : cursor;
            Vector2 start = new Vector2(Width / 2, Height - 48);
            if (!play.Releasing)
            {
                for (int i = 1; i < 26; i++)
                {
                    float u = (i + Time.unscaledTime * 4 % 1) / 27f;
                    Vector2 dot = Vector2.Lerp(start, end, u) + Vector2.up * (100 * u * (1 - u));
                    Box(dot, 4, 4, valid ? Mint : Gold);
                }
            }
            Card(drag, Vector2.Lerp(cursor + new Vector2(55, 64), end, t), -8 + 30 * t,
                .46f * (1 - t), false);
            if (valid)
            {
                float radius = 48 + 3 * Mathf.Sin(Time.unscaledTime * 9) - 30 * t;
                Ring(end, radius, Mint);
                Ring(end, radius + 6, Fade(Gold, .85f));
                for (int i = 0; i < 4; i++)
                {
                    Vector2 dir = Direction(i * Mathf.PI / 2);
                    Line(end + dir * (radius - 8), end + dir * (radius + 15), 3, Mint);
                }
                if (play.Releasing)
                    Burst(end, t * .65f);
            }
        }

        private void Card(int slot, Vector2 center, float angle, float size, bool selected)
        {
            var card = slots.GetCard(slot);
            if (!card || size < .01f)
                return;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix *= Matrix4x4.TRS(center, Quaternion.Euler(0, 0, angle), new Vector3(size, size, 1));
            Color edge = selected ? Mint : Gold;
            Box(new Vector2(4, 8), 176, 236, Fade(Color.black, .45f));
            Box(Vector2.zero, 170, 230, edge);
            Box(Vector2.zero, 166, 226, Ink);
            Box(Vector2.zero, 154, 214, Fade(edge, .52f));
            Box(Vector2.zero, 152, 212, new Color32(19, 47, 56, 255));
            Vector2 star = new Vector2(0, -34);
            Ring(star, 47, Fade(Gold, .52f));
            Ring(star, 39, Fade(Mint, .55f));
            for (int i = 0; i < 16; i++)
            {
                Vector2 d = Direction(i * Mathf.PI / 8);
                Line(star + d * 43, star + d * (i % 2 == 0 ? 54 : 47), 1.5f, Gold);
            }
            for (int i = 0; i < 8; i++)
            {
                Vector2 d = Direction(i * Mathf.PI / 4);
                Vector2 tip = star + d * (i % 2 == 0 ? 35 : 20);
                Line(tip, star + Direction((i + .5f) * Mathf.PI / 4) * 9, 2, Mint);
                Line(tip, star + Direction((i - .5f) * Mathf.PI / 4) * 9, 2, Gold);
            }
            Box(star, 7, 7, Gold);
            Box(new Vector2(0, 27), 130, 1, Fade(Gold, .65f));
            Label(new Vector2(0, 49), card.DisplayName, 20, Gold);
            Label(new Vector2(0, 81), selected ? $"对单体造成 {card.Damage:0.##} 点伤害" :
                $"{card.Damage:0.##}  伤害", selected ? 14 : 17, Color.white);
            GUI.matrix = old;
        }

        private static void Burst(Vector2 center, float t)
        {
            Color color = Fade(Gold, 1 - t);
            Ring(center, 20 + t * 76, color);
            for (int i = 0; i < 16; i++)
            {
                Vector2 dir = Direction(i * Mathf.PI / 8 + .18f);
                Vector2 p = center + dir * (12 + t * 78);
                Line(p, p + dir * (i % 2 == 0 ? 32 : 14), 3, color);
            }
        }

        private static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
        private static Vector2 Direction(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        private static void Ring(Vector2 p, float radius, Color color)
        {
            Vector2 previous = p + Vector2.right * radius;
            for (int i = 1; i <= 40; i++)
            {
                Vector2 next = p + Direction(i * Mathf.PI / 20) * radius;
                Line(previous, next, 2, color);
                previous = next;
            }
        }

        private static void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Matrix4x4 old = GUI.matrix;
            Vector2 delta = b - a;
            GUI.matrix *= Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
            Box(Vector2.right * (delta.magnitude / 2), delta.magnitude + 1, width, color);
            GUI.matrix = old;
        }

        private static void Box(Vector2 center, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - w / 2, center.y - h / 2, w, h), Texture2D.whiteTexture);
        }

        private void Label(Vector2 center, string text, int size, Color color)
        {
            style.fontSize = size;
            GUI.color = Color.white;
            style.normal.textColor = color;
            GUI.Label(new Rect(center.x - 150, center.y - 24, 300, 48), text, style);
        }
    }
}

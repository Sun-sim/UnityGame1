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
        private struct Pose
        {
            public Vector2 center;
            public float angle, size;

            public bool Contains(Vector2 p)
            {
                Vector2 local = Quaternion.Euler(0, 0, -angle) * (p - center);
                return Mathf.Abs(local.x) <= 85 * size && Mathf.Abs(local.y) <= 115 * size;
            }
        }

        private Pose[] poses;
        private Texture2D glow;
        private Collider focus;
        private Vector2 aim, grip;
        private float opened, grabbed, locked, tilt;
        private float[] raise;
        private float closed = -10;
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
            raise = new float[slots.Capacity];
            poses = new Pose[slots.Capacity];
        }

        private void OnDestroy()
        {
            if (glow) Destroy(glow);
        }

        private void Glow(Vector2 center, float diameter, Color color)
        {
            if (!glow)
            {
                glow = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), Vector2.one * 31.5f) / 32;
                    glow.SetPixel(x, y, Fade(Color.white, Mathf.Pow(Mathf.Max(0, 1 - d * d), 4)));
                }
                glow.Apply(false, true);
            }
            GUI.color = color;
            GUI.DrawTexture(new Rect(center - Vector2.one * (diameter / 2), Vector2.one * diameter), glow);
        }

        private void OnDisable()
        {
            if (play)
                play.CancelFromHud();
            ResetEffects();
        }

        private void ResetEffects()
        {
            impact = closed = -10;
            focus = null;
            count = 0;
            drag = hover = -1;
        }

        internal bool Open()
        {
            ResetEffects();
            for (int i = 0; i < slots.Capacity; i++)
            {
                lift[i] = 0;
                if (slots.GetCard(i))
                    hand[count++] = i;
            }
            opened = Time.unscaledTime;
            Layout();
            return count > 0;
        }

        internal void Drag(int slot)
        {
            drag = slot;
            hover = -1;
            grabbed = Time.unscaledTime;
            grip = poses[slot].center - cursor;
            tilt = 0;
        }

        internal void Close()
        {
            closed = Time.unscaledTime;
            focus = null;
            drag = hover = -1;
        }

        internal void Impact(float amount)
        {
            if (!isActiveAndEnabled || !play.isActiveAndEnabled) return;
            impact = Time.unscaledTime;
            lastTarget = aim;
            damage = "−" + amount.ToString("0.##");
        }

        private Vector2 ScreenPoint(Vector2 point) => new Vector2(point.x, Screen.height - point.y) / Mathf.Max(.001f, Scale);

        private Vector2 Dock(int slot) => new Vector2(Width / 2 + 59 - slots.Capacity * 21 + 42 * slot, Height - 39);

        private void Layout()
        {
            for (int i = 0; i < count; i++)
            {
                int slot = hand[i];
                float offset = i - (count - 1) * .5f;
                float t = Mathf.Clamp01((Time.unscaledTime - opened - i * .032f) / .21f);
                float back = 1 + (t - 1) * (t - 1) * (2.2f * t - 1);
                float h = Mathf.SmoothStep(0, 1, lift[slot]);
                Vector2 end = new Vector2(Width / 2 + offset * 170, Height - 162 + Mathf.Abs(offset) * 15);
                poses[slot] = new Pose
                {
                    center = Vector2.LerpUnclamped(Dock(slot), end, back)
                        + Vector2.down * (raise[slot] * h + 18 * Mathf.Sin(Mathf.PI * t)),
                    angle = offset * (10 * back + 16 * Mathf.Sin(Mathf.PI * t)) * (1 - h),
                    size = .17f + .83f * back + h * .14f
                };
            }
        }

        internal int Hover(Vector2 pointer)
        {
            cursor = ScreenPoint(pointer);
            Layout();
            if (hover >= 0 && poses[hover].Contains(cursor)) return hover;
            hover = -1;
            for (int i = count - 1; i >= 0; i--)
            {
                int slot = hand[i];
                if (!poses[slot].Contains(cursor)) continue;
                hover = slot;
                // 从底边进入时限制抬升，避免静止指针反复进出牌面。
                raise[slot] = Mathf.Clamp(Height - 162 + 124 - cursor.y, 0, 46);
                break;
            }
            return hover;
        }

        private void LateUpdate()
        {
            if (!play.isActiveAndEnabled)
            {
                ResetEffects();
                return;
            }
            if (!play.IsPlaying) return;
            float dt = Time.unscaledDeltaTime;
            if (drag < 0)
            {
                for (int i = 0; i < count; i++)
                {
                    int slot = hand[i];
                    lift[slot] = Mathf.MoveTowards(lift[slot], slot == hover ? 1 : 0, dt * 9);
                }
                return;
            }

            if (!play.Releasing && Mouse.current != null)
            {
                Vector2 next = ScreenPoint(Mouse.current.position.ReadValue());
                float speed = (next.x - cursor.x) / Mathf.Max(.001f, dt);
                tilt = Mathf.Lerp(tilt, Mathf.Clamp(speed * .009f, -13, 13), 1 - Mathf.Exp(-22 * dt));
                cursor = next;
            }
            if (focus != play.HighlightedCollider)
            {
                focus = play.HighlightedCollider;
                locked = Time.unscaledTime;
            }
            if (focus && play.TargetCamera)
                aim = ScreenPoint(play.TargetCamera.WorldToScreenPoint(focus.bounds.center));

            ref Pose held = ref poses[drag];
            Vector2 offset = new Vector2(Mathf.Min(94, Width - cursor.x - 54), Mathf.Min(88, Height - cursor.y - 65));
            if (cursor.x > Width - 124) offset.x = -94;
            if (cursor.y > Height - 126) offset.y = -88;
            grip = Vector2.Lerp(grip, offset, 1 - Mathf.Exp(-28 * dt));
            held.center = cursor + grip;
            held.angle = Mathf.Lerp(held.angle, tilt - 6, 1 - Mathf.Exp(-26 * dt));
            held.size = Mathf.Lerp(held.size, .49f, 1 - Mathf.Exp(-28 * dt));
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
                if (!play.isActiveAndEnabled) return;
                if (play.IsPlaying) DrawHand();
                else
                {
                    DrawDock();
                    float u = Mathf.SmoothStep(0, 1, (Time.unscaledTime - closed) / .16f);
                    if (u < 1)
                        for (int i = 0; i < count; i++)
                        {
                            int slot = hand[i];
                            Pose p = poses[slot];
                            Card(slot, Vector2.Lerp(p.center, Dock(slot), u) + Vector2.down * (24 * u * (1 - u)),
                                p.angle * (1 - u), Mathf.Lerp(p.size, .15f, u), false);
                        }
                }
                float t = (Time.unscaledTime - impact) / .52f;
                if (t < 1)
                {
                    Burst(lastTarget, t);
                    Vector2 number = lastTarget + (lastTarget.y < 180 ? Vector2.up : Vector2.down) * (72 + t * 40);
                    number.x = Mathf.Clamp(number.x, 50, Width - 50);
                    Label(number + Vector2.one * 2, damage, 34, Fade(Ink, 1 - t * t));
                    Label(number, damage, 34, Fade(Gold, 1 - t * t));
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
                Vector2 cell = Dock(i);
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
            Vector2 header = new Vector2(Width - 178, 91);
            Box(header, 268, 44, Fade(Ink, .88f));
            Label(header, play.Releasing ? "星芒落下" : drag < 0 ? "时停中   ·   拖动卡牌" :
                play.HighlightedCollider ? "松开施放" : "拖至敌人身上", 19, Gold);
            Label(new Vector2(Width - 102, 47), "Esc   取消", 17, Color.white);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    int slot = hand[i];
                    if (slot == drag || (slot == hover) != (pass == 1))
                        continue;
                    Pose p = poses[slot];
                    Card(slot, p.center, p.angle, p.size, slot == hover);
                }
            }
            if (drag >= 0) DrawCast();
        }

        private static Vector2 Arc(Vector2 a, Vector2 b, float t)
        {
            float bend = Mathf.Min(120, Vector2.Distance(a, b) * .55f);
            return Vector2.Lerp(a, b, t) + Vector2.down * (bend * t * (1 - t));
        }

        private void DrawCast()
        {
            Pose p = poses[drag];
            float t = play.Releasing ? play.HighlightProgress : 0;
            float charge = Mathf.SmoothStep(0, 1, t / .48f);
            float travel = Mathf.SmoothStep(0, 1, (t - .32f) / .68f);
            Vector2 end = focus ? aim : cursor;
            Color energy = focus ? Mint : Gold;
            Vector2 source = p.center;
            float phase = Time.unscaledTime * 3 % 1;
            for (int i = 0; i < 24; i++)
            {
                float u = i / 24f;
                if (!focus && i % 2 == 0) continue;
                Line(Arc(source, end, u), Arc(source, end, (i + 1) / 24f),
                    1 + (1 - u) * (focus ? 3 : 1), Fade(energy, focus ? .8f : .54f));
            }
            for (int i = 0; i < 3; i++)
                Glow(Arc(source, end, (phase + i) / 3), 16, energy);

            Card(drag, source, p.angle + charge * 35, p.size * (1 - charge), focus);
            float pickup = Mathf.Clamp01((Time.unscaledTime - grabbed) / .16f);
            if (pickup < 1) Ring(source, 32 + pickup * 60, Fade(Gold, 1 - pickup));
            if (!focus) return;

            float snap = Mathf.Clamp01((Time.unscaledTime - locked) / .12f);
            float radius = 43 + 22 * (1 - snap) * (1 - snap) - 21 * travel;
            Ring(end, radius, Mint);
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Direction(i * Mathf.PI / 2 + .785f + charge * .785f);
                Vector2 side = new Vector2(-d.y, d.x);
                Vector2 tip = end + d * (radius - 6);
                Line(tip, tip + d * 14 + side * 7, 3, Gold);
                Line(tip, tip + d * 14 - side * 7, 3, Gold);
            }
            if (!play.Releasing)
            {
                Vector2 preview = new Vector2(Mathf.Clamp(end.x, 90, Width - 90), end.y < 150 ? end.y + 166 : end.y - 78);
                Box(preview, 156, 30, Fade(Ink, .92f));
                Label(preview, $"单体  ·  {slots.GetCard(drag).Damage:0.##} 伤害", 17, Mint);
                return;
            }

            Vector2 head = Arc(source, end, travel);
            for (int i = 0; i < 7; i++)
            {
                Vector2 d = Direction(i * Mathf.PI * 2 / 7 + charge);
                Vector2 shard = source + d * (68 * (1 - charge));
                Line(shard, shard + d * 15, 3, Fade(Gold, 1 - charge));
                Glow(Arc(source, end, Mathf.Max(0, travel - i * .062f)), 42 - i * 4, Fade(Mint, .8f - i * .1f));
            }
            Glow(head, 100, Fade(Mint, .65f));
            Glow(head, 36, Color.white);
        }

        private void Card(int slot, Vector2 center, float angle, float size, bool selected)
        {
            var card = slots.GetCard(slot);
            if (!card || size < .01f)
                return;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix *= Matrix4x4.TRS(center, Quaternion.Euler(0, 0, angle), new Vector3(size, size, 1));
            Color edge = selected ? Mint : Gold;
            if (selected) Glow(Vector2.zero, 420, Fade(Mint, .38f));
            Box(new Vector2(4, 8), 176, 236, Fade(Color.black, .45f));
            Box(Vector2.zero, 170, 230, edge);
            Box(Vector2.zero, 166, 226, Ink);
            Box(Vector2.zero, 154, 214, Fade(edge, .52f));
            Box(Vector2.zero, 152, 212, new Color32(19, 47, 56, 255));
            Vector2 star = new Vector2(0, -34);
            Glow(star, 180, Fade(Mint, selected ? .4f : .22f));
            Glow(star, 64, Fade(Gold, .72f));
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 corner = new Vector2(74 * i, -104);
                Line(corner + Vector2.up * 30, corner - Vector2.right * (30 * i), 2, edge);
                Line(corner + Vector2.up * 18, corner - Vector2.right * (18 * i), 1, Gold);
                Box(new Vector2(64 * i, 92), 5, 5, edge);
            }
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
            bool detail = selected && size > .8f;
            Label(new Vector2(0, 81), detail ? $"对单体造成 {card.Damage:0.##} 点伤害" :
                $"{card.Damage:0.##}  伤害", detail ? 14 : 17, Color.white);
            GUI.matrix = old;
        }

        private void Burst(Vector2 center, float t)
        {
            float flash = Mathf.Pow(1 - t, 5);
            Glow(center, 280, Fade(Mint, flash));
            Glow(center, 142, Fade(Color.white, Mathf.Min(1, flash * 2)));
            Line(center - new Vector2(95, 68), center + new Vector2(95, 68), 9 * flash, Fade(Color.white, flash));
            Ring(center, 16 + 78 * (1 - Mathf.Pow(1 - t, 4)), Fade(Mint, (1 - t) * (1 - t)));
            Color color = Fade(Gold, 1 - t);
            Ring(center, 20 + t * 76, color);
            for (int i = 0; i < 16; i++)
            {
                Vector2 dir = Direction(i * Mathf.PI / 8 + .18f);
                Vector2 p = center + dir * (12 + (1 - Mathf.Pow(1 - t, 3)) * (62 + i % 3 * 17));
                Line(p, p + dir * (i % 2 == 0 ? 32 : 14) * (1 - t), 3 * (1 - t), color);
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

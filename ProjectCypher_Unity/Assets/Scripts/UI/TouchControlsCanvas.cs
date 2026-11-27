using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ProjectCypher.Combat;
using ProjectCypher.Input;
using ProjectCypher.Presentation;

namespace ProjectCypher.UI
{
    /// <summary>
    /// Programmatic Unity UGUI Touch Controls overlay for Android landscape play.
    /// Left side: 8-way directional virtual D-Pad (Left, Right, Up/Jump, Down/Crouch + diagonals).
    /// Right side: distinct Punch, Kick, Weapon, and Guard hold/tap buttons.
    /// Supports multi-touch via EventTrigger PointerDown/PointerUp callbacks.
    /// </summary>
    public class TouchControlsCanvas : MonoBehaviour
    {
        public LocalTouchInput TouchInput;
        private RectTransform _leftCluster;
        private RectTransform _rightCluster;
        private bool _leftHeld;
        private bool _rightHeld;
        private bool _upHeld;
        private bool _downHeld;

        public void BuildControls(Transform canvasParent, LocalTouchInput touchInput, Font font)
        {
            TouchInput = touchInput;

            // Left D-Pad cluster container
            _leftCluster = CreateContainer(canvasParent, "DPadCluster", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(230f, 210f), new Vector2(360f, 360f));

            CreateHoldButton(_leftCluster, "BtnLeft", "◀", new Vector2(-105f, 0f), new Vector2(96f, 92f),
                new Color(0.14f, 0.14f, 0.18f, 0.82f), font, v => { _leftHeld = v; SyncDpad(); });
            CreateHoldButton(_leftCluster, "BtnRight", "▶", new Vector2(105f, 0f), new Vector2(96f, 92f),
                new Color(0.14f, 0.14f, 0.18f, 0.82f), font, v => { _rightHeld = v; SyncDpad(); });
            CreateHoldButton(_leftCluster, "BtnUp", "▲", new Vector2(0f, 105f), new Vector2(92f, 96f),
                new Color(0.14f, 0.14f, 0.18f, 0.82f), font, v => { _upHeld = v; SyncDpad(); });
            CreateHoldButton(_leftCluster, "BtnDown", "▼", new Vector2(0f, -105f), new Vector2(92f, 96f),
                new Color(0.14f, 0.14f, 0.18f, 0.82f), font, v => { _downHeld = v; SyncDpad(); });

            // Diagonal helper pads for forward/back jump & low/high strikes
            CreateHoldButton(_leftCluster, "BtnUpLeft", "↖", new Vector2(-95f, 95f), new Vector2(72f, 72f),
                new Color(0.12f, 0.12f, 0.16f, 0.65f), font, v => { _upHeld = v; _leftHeld = v; SyncDpad(); });
            CreateHoldButton(_leftCluster, "BtnUpRight", "↗", new Vector2(95f, 95f), new Vector2(72f, 72f),
                new Color(0.12f, 0.12f, 0.16f, 0.65f), font, v => { _upHeld = v; _rightHeld = v; SyncDpad(); });
            CreateHoldButton(_leftCluster, "BtnDownLeft", "↙", new Vector2(-95f, -95f), new Vector2(72f, 72f),
                new Color(0.12f, 0.12f, 0.16f, 0.65f), font, v => { _downHeld = v; _leftHeld = v; SyncDpad(); });
            CreateHoldButton(_leftCluster, "BtnDownRight", "↘", new Vector2(95f, -95f), new Vector2(72f, 72f),
                new Color(0.12f, 0.12f, 0.16f, 0.65f), font, v => { _downHeld = v; _rightHeld = v; SyncDpad(); });

            // Right Action button cluster container
            _rightCluster = CreateContainer(canvasParent, "ActionCluster", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-240f, 210f), new Vector2(400f, 360f));

            // WEAPON / SLASH (Crimson Martial Arts Primary Button)
            CreateHoldButton(_rightCluster, "BtnWeapon", "SLASH", new Vector2(-95f, -10f), new Vector2(132f, 132f),
                new Color(0.76f, 0.14f, 0.14f, 0.90f), font, v => SetActionBtn(InputButtons.Weapon, v));

            // KICK (Amber/Gold Martial Arts Secondary Button)
            CreateHoldButton(_rightCluster, "BtnKick", "KICK", new Vector2(75f, 65f), new Vector2(126f, 126f),
                new Color(0.80f, 0.46f, 0.10f, 0.88f), font, v => SetActionBtn(InputButtons.Kick, v));

            // PUNCH (Warm Bronze Fist Button)
            CreateHoldButton(_rightCluster, "BtnPunch", "FIST", new Vector2(-80f, 115f), new Vector2(104f, 92f),
                new Color(0.55f, 0.28f, 0.14f, 0.86f), font, v => SetActionBtn(InputButtons.Punch, v));

            // BLOCK (Steel Blue Guard Button)
            CreateHoldButton(_rightCluster, "BtnBlock", "GUARD", new Vector2(80f, -85f), new Vector2(118f, 96f),
                new Color(0.18f, 0.36f, 0.58f, 0.86f), font, v => SetActionBtn(InputButtons.Block, v));

            ApplyScale();
        }

        private void OnDisable()
        {
            ResetTouchState();
        }

        public void ResetTouchState()
        {
            _leftHeld = false;
            _rightHeld = false;
            _upHeld = false;
            _downHeld = false;
            TouchInput?.ResetBuffer();
        }

        private void SyncDpad()
        {
            if (TouchInput == null) return;
            sbyte x = 0;
            if (_leftHeld && !_rightHeld) x = -1;
            else if (_rightHeld && !_leftHeld) x = 1;

            sbyte y = 0;
            if (_upHeld && !_downHeld) y = 1;
            else if (_downHeld && !_upHeld) y = -1;

            TouchInput.SetDirection(x, y);
        }

        private void SetActionBtn(InputButtons button, bool down)
        {
            if (TouchInput == null) return;
            if (down) TouchInput.SetButtonDown(button);
            else TouchInput.SetButtonUp(button);
        }

        public void ApplyScale()
        {
            float s = CypherSettings.TouchButtonScale;
            if (_leftCluster != null) _leftCluster.localScale = new Vector3(s, s, 1f);
            if (_rightCluster != null) _rightCluster.localScale = new Vector3(s, s, 1f);
        }

        private static RectTransform CreateContainer(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static void CreateHoldButton(
            RectTransform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            Color baseColor,
            Font font,
            System.Action<bool> onHoldChanged)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = baseColor;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.78f, 0.42f, 0.45f);
            outline.effectDistance = new Vector2(2f, -2f);

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.fontStyle = FontStyle.Bold;
            txt.fontSize = label.Length > 2 ? 24 : 32;
            txt.color = new Color(0.96f, 0.94f, 0.88f, 1f);
            txt.raycastTarget = false;

            var trigger = go.GetComponent<EventTrigger>();

            var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ =>
            {
                img.color = Color.Lerp(baseColor, Color.white, 0.28f);
                onHoldChanged?.Invoke(true);
            });
            trigger.triggers.Add(downEntry);

            var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            upEntry.callback.AddListener(_ =>
            {
                img.color = baseColor;
                onHoldChanged?.Invoke(false);
            });
            trigger.triggers.Add(upEntry);

            var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ =>
            {
                img.color = baseColor;
                onHoldChanged?.Invoke(false);
            });
            trigger.triggers.Add(exitEntry);
        }
    }
}

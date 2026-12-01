// StudentWork: the demo arc for Cincinnati Hippo mode. A title card at Play, an escape checklist and timer
// in the Game view's top-right corner, a short toast as each goal is reached, and a finish panel with
// the time and a Restart button once the hippo reaches the river. Goals are HippoGoal components on the
// same object; they can be reached in any order, and the finish goal ends the run on its own.
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DigiPhantLocomotion))]
    public class HippoEscapeGame : MonoBehaviour
    {
        public string title = "CINCINNATI HIPPO";
        public string subtitle = "Escape from the Queen City Zoo";
        [Min(0)] public float titleSeconds = 4;
        [Min(0)] public float toastSeconds = 2.5f;

        public IReadOnlyList<HippoGoal> Goals => goals;
        public bool Finished { get; private set; }
        public float ElapsedSeconds { get; private set; }

        readonly List<HippoGoal> goals = new List<HippoGoal>();
        readonly HashSet<HippoGoal> done = new HashSet<HippoGoal>();
        DigiPhantLocomotion locomotion;
        CincinnatiCourse course;
        bool timing, initialised;
        float shownAt, toastAt = -100;
        string toastText;

        static readonly Color Panel = new Color(.08f, .1f, .16f, .82f), Accent = new Color(1, .82f, .25f),
            Done = new Color(.36f, .85f, .45f), Text = new Color(.97f, .96f, .92f), Dim = new Color(.97f, .96f, .92f, .55f);
        GUIStyle titleStyle, subtitleStyle, bodyStyle, headerStyle, buttonStyle;
        int styledFor;

        void Awake() => Initialise();
        void Start() { shownAt = Time.time; }

        public void Initialise()
        {
            if (initialised) return;
            initialised = true;
            locomotion = GetComponent<DigiPhantLocomotion>();
            course = FindFirstObjectByType<CincinnatiCourse>();
            GetComponents(goals);
            foreach (var g in goals)
            {
                var goal = g;
                goal.ActionStarted += () => MarkReached(goal);
            }
            if (course != null) locomotion.constrainTravel = course.Clamp;
        }

        public bool IsDone(HippoGoal goal) => done.Contains(goal);

        public void MarkReached(HippoGoal goal)
        {
            if (Finished || goal == null) return;
            if (done.Add(goal) && !string.IsNullOrEmpty(goal.toast)) ShowToast(goal.toast);
            if (goal.isFinish) Finished = true;
        }

        /// Advances the timer: it starts the first time the hippo moves and stops at the finish.
        public void Tick(float dt)
        {
            if (!timing && locomotion != null && Mathf.Abs(locomotion.CurrentSpeed) > 0) timing = true;
            if (timing && !Finished) ElapsedSeconds += dt;
        }

        void Update() => Tick(Time.deltaTime);

        public void Restart()
        {
            done.Clear();
            Finished = timing = false;
            ElapsedSeconds = 0;
            toastAt = -100;
            locomotion.StopMotion();
            locomotion.ResetPosition(recalibrate: false);
            foreach (var g in goals) g.Rearm();
        }

        public static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        void ShowToast(string text) { toastText = text; toastAt = Time.time; }

        // ---------------------------------------------------------------- Overlay
        Rect Viewport()
        {
            var cam = locomotion != null ? locomotion.followCamera : null;
            if (cam == null) return new Rect(0, 0, Screen.width, Screen.height);
            Rect p = cam.pixelRect; // Bottom-left origin; GUI uses top-left.
            return new Rect(p.x, Screen.height - p.yMax, p.width, p.height);
        }

        void Styles(float unit)
        {
            int key = Mathf.RoundToInt(unit * 10);
            if (titleStyle != null && styledFor == key) return;
            styledFor = key;
            GUIStyle Make(float size, FontStyle style, Color colour, TextAnchor anchor) => new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(size * unit), fontStyle = style, alignment = anchor, wordWrap = false, normal = { textColor = colour } };
            titleStyle = Make(3.2f, FontStyle.Bold, Accent, TextAnchor.MiddleCenter);
            subtitleStyle = Make(1.5f, FontStyle.Bold, Text, TextAnchor.MiddleCenter);
            headerStyle = Make(.95f, FontStyle.Bold, Accent, TextAnchor.MiddleLeft);
            bodyStyle = Make(.9f, FontStyle.Normal, Text, TextAnchor.MiddleLeft);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(1.1f * unit), fontStyle = FontStyle.Bold };
        }

        static void Fill(Rect r, Color colour)
        {
            var previous = GUI.color; GUI.color = colour;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void OnGUI()
        {
            if (goals.Count == 0) return;
            Rect view = Viewport();
            float unit = Mathf.Max(10, view.height / 36);
            Styles(unit);
            float since = Time.time - shownAt;
            if (since < titleSeconds) TitleCard(view, unit, Mathf.Clamp01((titleSeconds - since) / .6f));
            Checklist(view, unit);
            if (Time.time - toastAt < toastSeconds && !Finished) Toast(view, unit, Mathf.Clamp01((toastSeconds - (Time.time - toastAt)) / .5f));
            if (Finished) FinishPanel(view, unit);
        }

        void TitleCard(Rect view, float unit, float alpha)
        {
            var previous = GUI.color; GUI.color = new Color(1, 1, 1, alpha);
            var band = new Rect(view.x, view.y + view.height * .32f, view.width, unit * 7.5f);
            Fill(band, Panel);
            GUI.Label(new Rect(band.x, band.y + unit * .6f, band.width, unit * 3.6f), title, titleStyle);
            GUI.Label(new Rect(band.x, band.y + unit * 4f, band.width, unit * 1.8f), subtitle, subtitleStyle);
            var hint = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Dim } };
            GUI.Label(new Rect(band.x, band.y + unit * 5.7f, band.width, unit * 1.3f), "Thumbs up to walk  ·  two thumbs to run  ·  lean to steer", hint);
            GUI.color = previous;
        }

        void Checklist(Rect view, float unit)
        {
            float w = unit * 13, row = unit * 1.55f, h = unit * 2.2f + row * goals.Count + unit * 1.6f;
            var box = new Rect(view.xMax - w - unit, view.y + unit, w, h);
            Fill(box, Panel);
            Fill(new Rect(box.x, box.y, unit * .25f, box.height), Accent);
            GUI.Label(new Rect(box.x + unit, box.y + unit * .4f, w - unit * 2, unit * 1.4f), "ESCAPE PLAN", headerStyle);
            for (int i = 0; i < goals.Count; i++)
            {
                bool isDone = done.Contains(goals[i]);
                float y = box.y + unit * 2.1f + i * row;
                var tick = new Rect(box.x + unit, y + row * .2f, row * .6f, row * .6f);
                Fill(tick, isDone ? Done : Dim);
                if (!isDone) Fill(new Rect(tick.x + 2, tick.y + 2, tick.width - 4, tick.height - 4), Panel);
                var style = new GUIStyle(bodyStyle) { normal = { textColor = isDone ? Done : Text } };
                GUI.Label(new Rect(tick.xMax + unit * .6f, y, w - unit * 3, row), goals[i].goalLabel, style);
            }
            GUI.Label(new Rect(box.x + unit, box.yMax - unit * 1.5f, w - unit * 2, unit * 1.3f),
                "Time  " + FormatTime(ElapsedSeconds) + "     Goals  " + done.Count + " / " + goals.Count, headerStyle);
        }

        void Toast(Rect view, float unit, float alpha)
        {
            var previous = GUI.color; GUI.color = new Color(1, 1, 1, alpha);
            var size = subtitleStyle.CalcSize(new GUIContent(toastText));
            var r = new Rect(view.center.x - size.x / 2 - unit, view.y + unit * 1.2f, size.x + unit * 2, unit * 2.6f);
            Fill(r, Panel);
            Fill(new Rect(r.x, r.yMax - unit * .2f, r.width, unit * .2f), Done);
            GUI.Label(r, toastText, subtitleStyle);
            GUI.color = previous;
        }

        void FinishPanel(Rect view, float unit)
        {
            float w = unit * 20, h = unit * 11;
            var r = new Rect(view.center.x - w / 2, view.center.y - h / 2, w, h);
            Fill(r, Panel);
            Fill(new Rect(r.x, r.y, r.width, unit * .3f), Accent);
            GUI.Label(new Rect(r.x, r.y + unit * .9f, w, unit * 3), "The hippo is free!", titleStyle);
            GUI.Label(new Rect(r.x, r.y + unit * 4f, w, unit * 1.8f), "Time: " + FormatTime(ElapsedSeconds), subtitleStyle);
            var dim = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Dim } };
            GUI.Label(new Rect(r.x, r.y + unit * 5.8f, w, unit * 1.3f), "Goals reached: " + done.Count + " / " + goals.Count, dim);
            if (GUI.Button(new Rect(r.center.x - unit * 4, r.yMax - unit * 3.4f, unit * 8, unit * 2.2f), "Restart", buttonStyle)) Restart();
        }
    }
}

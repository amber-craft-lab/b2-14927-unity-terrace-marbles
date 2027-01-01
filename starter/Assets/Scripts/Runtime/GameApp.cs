using System;
using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>Player shell: level select, placement input, HUD, effects and the agent command line.</summary>
    public sealed class GameApp : MonoBehaviour
    {
        const float ViewWidth = 1280f, ViewHeight = 720f, PixelsPerUnit = 72f;

        Camera view;
        AudioSource audioSource;
        SaveData save;
        GameSession session;
        string selected;
        int selectedPlacement;
        float ghostAngle;
        string message = "";
        bool loading;
        bool resultHandled;
        int stars;
        GameObject overlay, ghost;
        SpriteRenderer ghostRenderer;
        string ghostItem;
        readonly List<Vector2> trail = new List<Vector2>();
        readonly List<Vector2> lastTrail = new List<Vector2>();
        readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
        int dotCursor, trailStep;
        GUIStyle title, label, button;

        void Awake()
        {
            string script = Argument("-agentScript");
            if (script != null)
            {
                int code = AgentBridge.RunFile(script, Argument("-report"));
                Application.Quit(code);
                enabled = false;
                return;
            }

            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            SimClock.UseScriptedPhysics();
            view = Camera.main;
            if (view == null)
            {
                view = new GameObject("Main Camera").AddComponent<Camera>();
                view.tag = "MainCamera";
            }
            view.orthographic = true;
            view.orthographicSize = ViewHeight / PixelsPerUnit * 0.5f;
            view.transform.position = new Vector3(0f, 0f, -10f);
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.16f, 0.1f, 0.16f);
            if (view.GetComponent<AudioListener>() == null) view.gameObject.AddComponent<AudioListener>();
            audioSource = gameObject.AddComponent<AudioSource>();
            save = SaveData.Load();
            if (save.Recovered) message = "Saved progress was unreadable. Starting fresh.";
            Art.Attach(transform, "dusk", new Vector2(ViewWidth, ViewHeight) / PixelsPerUnit, Vector2.zero, -10);
            Debug.Log("[marble] ready");
        }

        static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        void OpenLevel(string id)
        {
            if (loading) return;
            loading = true;
            StartCoroutine(LevelLoader.LoadAsync(id, level =>
            {
                loading = false;
                CloseLevel();
                session = new GameSession(level);
                session.Bounced += () => Play("bounce");
                session.GateOpened += () => Play("gate");
                message = level.hint;
                selected = null;
                Debug.Log("[marble] level " + level.id + " ready");
            }, error =>
            {
                loading = false;
                CloseLevel();
                message = "Could not load level. " + error;
                Debug.Log("[marble] load failed " + error);
            }));
        }

        void CloseLevel()
        {
            session?.Dispose();
            session = null;
            trail.Clear();
            lastTrail.Clear();
            selectedPlacement = 0;
            resultHandled = false;
        }

        void Play(string clip)
        {
            var audio = Resources.Load<AudioClip>("Audio/" + clip);
            if (audio != null) audioSource.PlayOneShot(audio);
        }

        void Update()
        {
            FitCamera();
            if (session != null)
            {
                int before = session.Steps;
                session.Advance(Mathf.Min(Time.deltaTime, 0.1f));
                if (session.Steps > before && session.Steps >= trailStep)
                {
                    trail.Add(session.Marble.position);
                    trailStep = session.Steps + 4;
                }
                if (!resultHandled && (session.State == GameState.Win || session.State == GameState.Fail)) Finish();
            }
            DrawOverlay();
        }

        void FitCamera()
        {
            float screen = (float)Screen.width / Mathf.Max(1, Screen.height);
            float target = ViewWidth / ViewHeight;
            view.rect = screen > target
                ? new Rect((1f - target / screen) * 0.5f, 0f, target / screen, 1f)
                : new Rect(0f, (1f - screen / target) * 0.5f, 1f, screen / target);
        }

        void Finish()
        {
            resultHandled = true;
            lastTrail.Clear();
            lastTrail.AddRange(trail);
            bool win = session.State == GameState.Win;
            if (win)
            {
                stars = SaveData.StarsFor(session.Rules.Placements.Count, session.Level.par);
                save.Record(session.Level.id, stars);
                save.Store();
            }
            Play(win ? "win" : "fail");
            Debug.Log("[marble] result " + session.State + " steps=" + session.Steps + " " + session.FailReason);
        }

        void StartRun()
        {
            if (session == null || !session.Run()) return;
            trail.Clear();
            trailStep = 0;
            resultHandled = false;
            selected = null;
            Debug.Log("[marble] run " + session.Level.id);
        }

        void Restart()
        {
            if (session == null) return;
            if (session.State == GameState.Simulate)
            {
                lastTrail.Clear();
                lastTrail.AddRange(trail);
            }
            session.ResetToBuild();
            resultHandled = false;
            selectedPlacement = 0;
        }

        void TogglePause()
        {
            if (session != null) session.Rules.SetPaused(!session.Rules.Paused);
        }

        void Turn(float step)
        {
            var placement = session.Rules.Get(selectedPlacement);
            if (selected == null && placement != null)
            {
                session.Rotate(placement.id, placement.angle + step);
                return;
            }
            ghostAngle = PlacementRules.SnapAngle(ghostAngle + step);
        }

        static Vector2 ToWorld(Vector2 gui) => new Vector2((gui.x - ViewWidth * 0.5f) / PixelsPerUnit, (ViewHeight * 0.5f - gui.y) / PixelsPerUnit);

        static Vector2 ToGui(Vector2 world) => new Vector2(ViewWidth * 0.5f + world.x * PixelsPerUnit, ViewHeight * 0.5f - world.y * PixelsPerUnit);

        void OnGUI()
        {
            if (view == null) return;
            float scale = Mathf.Min(Screen.width / ViewWidth, Screen.height / ViewHeight);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - ViewWidth * scale) * 0.5f, (Screen.height - ViewHeight * scale) * 0.5f, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                label = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
                button = new GUIStyle(GUI.skin.button) { fontSize = 18 };
            }

            if (Event.current.type == EventType.Repaint) pointer = ToWorld(Event.current.mousePosition);
            if (session == null) DrawLevelSelect();
            else DrawLevel();
        }

        void DrawLevelSelect()
        {
            GUI.Label(new Rect(240, 70, 800, 60), "Terrace Marbles", title);
            for (int i = 0; i < LevelLoader.LevelIds.Length; i++)
            {
                string id = LevelLoader.LevelIds[i];
                save.Stars.TryGetValue(id, out int best);
                string text = "Level " + (i + 1) + (best > 0 ? "   " + new string('*', best) : "");
                if (GUI.Button(new Rect(440, 170 + i * 70, 400, 54), text, button)) OpenLevel(id);
            }
            GUI.Label(new Rect(140, 610, 1000, 60), loading ? "Loading..." : message, label);
        }

        void DrawLevel()
        {
            var level = session.Level;
            bool building = session.State == GameState.Build;
            int slot = 0;
            foreach (string item in Items.All)
            {
                if (!level.inventory.ContainsKey(item)) continue;
                GUI.enabled = building && session.Rules.Remaining(item) > 0;
                string text = (selected == item ? "> " : "") + item + " x" + session.Rules.Remaining(item);
                if (GUI.Button(new Rect(12 + slot * 132, 8, 126, 36), text, button))
                {
                    selected = item;
                    selectedPlacement = 0;
                }
                slot++;
            }

            GUI.enabled = building;
            if (GUI.Button(new Rect(780, 8, 96, 36), "Run", button)) StartRun();
            GUI.enabled = session.State == GameState.Simulate;
            if (GUI.Button(new Rect(882, 8, 96, 36), session.Rules.Paused ? "Resume" : "Pause", button)) TogglePause();
            GUI.enabled = true;
            if (GUI.Button(new Rect(984, 8, 96, 36), "Reset", button)) Restart();
            if (GUI.Button(new Rect(1086, 8, 96, 36), "Levels", button))
            {
                CloseLevel();
                return;
            }

            GUI.Label(new Rect(12, 682, 420, 30), level.id + "  " + level.name + "   par " + level.par, label);
            GUI.Label(new Rect(440, 682, 600, 30), message, label);
            GUI.Label(new Rect(1050, 682, 220, 30), "angle " + Mathf.RoundToInt(ghostAngle) + " deg   Q / E", label);

            foreach (var plate in session.Plates)
            {
                Vector2 at = ToGui((Vector2)plate.transform.position + Vector2.up * 0.75f);
                GUI.Label(new Rect(at.x - 80, at.y - 12, 160, 26),
                    plate.IsOpen ? "OPEN" : plate.CurrentMass.ToString("0.#") + " / " + PressurePlate.RequiredMass + " kg", label);
            }

            HandleInput(Event.current, building);

            if (session.State == GameState.Win || session.State == GameState.Fail)
            {
                bool win = session.State == GameState.Win;
                GUI.Box(new Rect(440, 220, 400, 170), "");
                GUI.Label(new Rect(440, 230, 400, 60), win ? "Landed!  " + new string('*', stars) : "Try again", title);
                GUI.Label(new Rect(440, 290, 400, 30), win ? "Items used: " + session.Rules.Placements.Count : "Reason: " + session.FailReason, label);
                if (GUI.Button(new Rect(500, 335, 130, 40), "Retry", button)) Restart();
                if (GUI.Button(new Rect(650, 335, 130, 40), "Levels", button)) CloseLevel();
            }
        }

        void HandleInput(Event e, bool building)
        {
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Q) Turn(PlacementRules.AngleStep);
                else if (e.keyCode == KeyCode.E) Turn(-PlacementRules.AngleStep);
                else if (e.keyCode == KeyCode.Space) StartRun();
                else if (e.keyCode == KeyCode.R) Restart();
                else if (e.keyCode == KeyCode.P) TogglePause();
                else if (e.keyCode == KeyCode.Escape) CloseLevel();
                return;
            }
            if (!building || e.mousePosition.y < 52f || e.mousePosition.y > 680f) return;
            if (e.type == EventType.ScrollWheel)
            {
                Turn(e.delta.y > 0f ? -PlacementRules.AngleStep : PlacementRules.AngleStep);
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDown) return;

            Vector2 at = ToWorld(e.mousePosition);
            if (e.button == 1)
            {
                var hit = PlacementAt(at);
                if (hit != null) session.Remove(hit.id);
                selected = null;
            }
            else if (selected != null)
            {
                string code = session.Place(selected, at.x, at.y, ghostAngle, out var placement);
                Debug.Log("[marble] place " + selected + " " + code);
                if (code == PlacementCodes.Ok)
                {
                    Play("place");
                    selectedPlacement = placement.id;
                    if (session.Rules.Remaining(selected) == 0) selected = null;
                    message = "";
                }
                else message = code;
            }
            else
            {
                var hit = PlacementAt(at);
                selectedPlacement = hit?.id ?? 0;
                if (hit != null) ghostAngle = hit.angle;
            }
            e.Use();
        }

        Placement PlacementAt(Vector2 at)
        {
            var probe = new Box(at, new Vector2(0.15f, 0.15f), 0f);
            foreach (var p in session.Rules.Placements)
                if (probe.Overlaps(new Box(new Vector2(p.x, p.y), Items.Size(p.item), p.angle))) return p;
            return null;
        }

        void Dot(Vector2 at, float size, Color color)
        {
            if (dotCursor == dots.Count)
            {
                var created = Art.Attach(overlay.transform, "dot", Vector2.one * 0.08f, Vector2.zero, 12);
                if (created == null) return;
                dots.Add(created);
            }
            var dot = dots[dotCursor++];
            dot.gameObject.SetActive(true);
            dot.transform.position = new Vector3(at.x, at.y, 0f);
            dot.transform.localScale = Vector3.one * (size / dot.sprite.bounds.size.x);
            dot.color = color;
        }

        void Ring(Vector2 center, float radius, float progress)
        {
            const int count = 24;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f / count;
                bool filled = i < Mathf.RoundToInt(progress * count);
                Dot(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, filled ? 0.11f : 0.06f,
                    filled ? new Color(1f, 0.82f, 0.35f) : new Color(1f, 1f, 1f, 0.35f));
            }
        }

        void DrawOverlay()
        {
            if (overlay == null) overlay = new GameObject("Overlay");
            dotCursor = 0;
            if (ghost != null) ghost.SetActive(false);

            if (session != null)
            {
                var path = session.State == GameState.Build ? lastTrail : trail;
                for (int i = 0; i < path.Count; i += 2) Dot(path[i], 0.07f, new Color(1f, 0.93f, 0.8f, 0.6f));

                foreach (var plate in session.Plates)
                    Ring((Vector2)plate.transform.position + Vector2.up * 0.75f, 0.34f, plate.Progress);
                if (session.Goal.HeldSteps > 0)
                    Ring(session.Goal.Zone.center + Vector2.up * 0.7f, 0.3f, session.Goal.Progress);

                if (session.State == GameState.Build)
                {
                    DrawPreview();
                    DrawGhost();
                }
            }
            for (int i = dotCursor; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
        }

        // Dashed preview of the free fall from the spawn point to the first obstacle.
        void DrawPreview()
        {
            Vector2 start = session.Marble.position;
            for (int i = 1; i < 40; i++)
            {
                float t = i * 0.05f;
                Vector2 at = start + Physics2D.gravity * (0.5f * t * t);
                var hit = Physics2D.OverlapCircle(at, Geometry.MarbleRadius);
                if (hit != null && hit.attachedRigidbody != session.Marble) break;
                if (at.y < -5f) break;
                Dot(at, 0.06f, new Color(1f, 1f, 1f, 0.5f));
            }
        }

        void DrawGhost()
        {
            if (selected == null) return;
            if (ghost == null || ghostItem != selected)
            {
                if (ghost != null) Destroy(ghost);
                ghost = new GameObject("Ghost");
                ghostItem = selected;
                ghostRenderer = Art.Attach(ghost.transform, selected, Items.Size(selected), Vector2.zero, 11);
            }
            if (ghostRenderer == null) return;
            // The pointer comes from IMGUI events, which work with either input backend.
            Vector2 at = pointer;
            string code = session.Rules.Probe(selected, at.x, at.y, ghostAngle, out var candidate);
            ghost.SetActive(true);
            ghost.transform.position = new Vector3(candidate.x, candidate.y, 0f);
            ghost.transform.rotation = Quaternion.Euler(0f, 0f, candidate.angle);
            ghostRenderer.color = code == PlacementCodes.Ok ? new Color(0.7f, 1f, 0.7f, 0.6f) : new Color(1f, 0.4f, 0.4f, 0.6f);
        }

        Vector2 pointer;
    }
}

using System.Collections.Generic;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.MoveEditor
{
    /// <summary>
    /// Frame-by-frame move editor: pick a character and a move, scrub its frames, see the posed model behind
    /// the boxes, and drag hitboxes and hurtboxes into place. Edits go straight into the MoveData asset
    /// (with undo), which the next match bakes; the validation panel shows what the baker would reject.
    /// </summary>
    public sealed class MoveEditorWindow : EditorWindow
    {
        const float SideWidth = 230f;
        const float PixelsPerMeterAtZoom1 = 140f;

        enum BoxKind { None, Hit, Hurt, Throw }

        struct BoxSelection
        {
            public BoxKind Kind;
            public int Index;
            public bool Valid => Kind != BoxKind.None;
        }

        CharacterData _character;
        int _moveIndex;
        int _frame = 1;
        float _zoom = 1f;
        Vector2 _listScroll;
        BoxSelection _selected;
        FighterAnimationSet _animations;
        GameObject _modelPrefab;
        MovePosePreview _preview;
        bool _playing;
        double _lastTick;

        // Dragging
        int _dragHandle = -1; // 0-3 edges (L, R, B, T), 4 = move
        Vector2 _dragStartMouse;
        RectCm _dragStartBox;

        [MenuItem("Concept Haus/Move Editor")]
        public static void Open() => GetWindow<MoveEditorWindow>("Move Editor");

        public static void Open(CharacterData character, string moveId)
        {
            var w = GetWindow<MoveEditorWindow>("Move Editor");
            w._character = character;
            w._moveIndex = Mathf.Max(0, character.moves.FindIndex(m => m != null && m.id == moveId));
            w._frame = 1;
        }

        MoveData Move => _character != null && _moveIndex >= 0 && _moveIndex < _character.moves.Count ? _character.moves[_moveIndex] : null;

        void OnEnable()
        {
            _animations = LoadPref<FighterAnimationSet>("Animations");
            _modelPrefab = LoadPref<GameObject>("Model");
            _character ??= LoadPref<CharacterData>("Character");
            Undo.undoRedoPerformed += Repaint;
            EditorApplication.update += Tick;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
            EditorApplication.update -= Tick;
            _preview?.Dispose();
            _preview = null;
        }

        void Tick()
        {
            if (!_playing || Move == null) return;
            double now = EditorApplication.timeSinceStartup;
            if (now - _lastTick < 1.0 / 60.0) return;
            _lastTick = now;
            _frame = _frame >= Move.TotalFrames ? 1 : _frame + 1;
            Repaint();
        }

        void OnGUI()
        {
            DrawToolbar();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(SideWidth)))
                    DrawSidebar();

                using (new EditorGUILayout.VerticalScope())
                {
                    if (Move == null)
                    {
                        EditorGUILayout.HelpBox("Pick a character and a move.", MessageType.Info);
                        return;
                    }
                    DrawTimeline();
                    var canvas = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                    DrawCanvas(canvas);
                    DrawSelectedInspector();
                }
            }
            HandleKeys();
        }

        // ---------------------------------------------------------------- toolbar and sidebar

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                _character = (CharacterData)EditorGUILayout.ObjectField(_character, typeof(CharacterData), false, GUILayout.Width(180));
                _animations = (FighterAnimationSet)EditorGUILayout.ObjectField(_animations, typeof(FighterAnimationSet), false, GUILayout.Width(180));
                _modelPrefab = (GameObject)EditorGUILayout.ObjectField(_modelPrefab, typeof(GameObject), false, GUILayout.Width(180));
                if (EditorGUI.EndChangeCheck())
                {
                    SavePref("Character", _character);
                    SavePref("Animations", _animations);
                    SavePref("Model", _modelPrefab);
                    _preview?.Dispose();
                    _preview = null;
                    _selected = default;
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label("Zoom", EditorStyles.miniLabel);
                _zoom = GUILayout.HorizontalSlider(_zoom, 0.5f, 3f, GUILayout.Width(100));
            }
        }

        void DrawSidebar()
        {
            if (_character == null)
            {
                EditorGUILayout.HelpBox("Character, animation set and model (the Humanoid FBX) go in the toolbar.", MessageType.None);
                return;
            }
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
            for (int i = 0; i < _character.moves.Count; i++)
            {
                var m = _character.moves[i];
                if (m == null) continue;
                var style = i == _moveIndex ? EditorStyles.whiteLabel : EditorStyles.label;
                var r = EditorGUILayout.GetControlRect();
                if (i == _moveIndex) EditorGUI.DrawRect(r, new Color(0.24f, 0.37f, 0.6f));
                if (GUI.Button(r, $"{m.id}   {m.startup}/{m.active}/{m.recovery}", style))
                {
                    _moveIndex = i;
                    _frame = Mathf.Clamp(_frame, 1, m.TotalFrames);
                    _selected = default;
                    GUI.FocusControl(null);
                }
            }
            EditorGUILayout.EndScrollView();

            var move = Move;
            if (move == null) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(move.displayName, EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Total {move.TotalFrames}f   hit {Signed(move.onHit)}   block {Signed(move.onBlock)}");
            if (GUILayout.Button("Select asset")) Selection.activeObject = move;

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Hitbox")) AddHitbox(move);
                if (GUILayout.Button("+ Hurtbox")) AddHurtbox(move);
            }
            using (new EditorGUI.DisabledScope(!_selected.Valid || _selected.Kind == BoxKind.Throw))
                if (GUILayout.Button("Delete selected box")) DeleteSelected(move);

            EditorGUILayout.Space();
            var errors = Validate(move);
            if (errors.Count == 0) EditorGUILayout.HelpBox("Bakes cleanly.", MessageType.Info);
            else EditorGUILayout.HelpBox(string.Join("\n", errors), MessageType.Error);
        }

        // ---------------------------------------------------------------- timeline

        void DrawTimeline()
        {
            var move = Move;
            int total = move.TotalFrames;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("|<", GUILayout.Width(28))) _frame = 1;
                if (GUILayout.Button("<", GUILayout.Width(28))) _frame = Mathf.Max(1, _frame - 1);
                _playing = GUILayout.Toggle(_playing, _playing ? "Pause" : "Play", "Button", GUILayout.Width(50));
                if (GUILayout.Button(">", GUILayout.Width(28))) _frame = Mathf.Min(total, _frame + 1);
                if (GUILayout.Button(">|", GUILayout.Width(28))) _frame = total;
                _frame = EditorGUILayout.IntSlider(_frame, 1, total);
            }

            // Frame strip: startup green, active red, recovery blue; cancel windows marked underneath.
            var strip = GUILayoutUtility.GetRect(10, 18, GUILayout.ExpandWidth(true));
            float w = strip.width / total;
            for (int f = 1; f <= total; f++)
            {
                var cell = new Rect(strip.x + (f - 1) * w, strip.y, Mathf.Max(1, w - 1), 12);
                var color = f < move.startup ? new Color(0.2f, 0.7f, 0.3f)
                          : f < move.startup + move.active ? new Color(0.85f, 0.2f, 0.2f)
                          : new Color(0.25f, 0.45f, 0.85f);
                if (f == _frame) color = Color.white;
                EditorGUI.DrawRect(cell, color);
                foreach (var c in move.cancels)
                    if (f >= c.from && f <= c.to) EditorGUI.DrawRect(new Rect(cell.x, strip.y + 13, cell.width, 3), new Color(1f, 0.8f, 0.2f));
                foreach (var inv in move.invulnerable)
                    if (f >= inv.from && f <= inv.to) EditorGUI.DrawRect(new Rect(cell.x, strip.y + 16, cell.width, 2), Color.white);
            }
            if (Event.current.type == EventType.MouseDown && strip.Contains(Event.current.mousePosition))
            {
                _frame = Mathf.Clamp(1 + (int)((Event.current.mousePosition.x - strip.x) / w), 1, total);
                Event.current.Use();
            }
            string phase = _frame < move.startup ? "startup" : _frame < move.startup + move.active ? "ACTIVE" : "recovery";
            EditorGUILayout.LabelField($"Frame {_frame} / {total}  ({phase})   yellow = cancel window, white = invulnerable", EditorStyles.miniLabel);
        }

        // ---------------------------------------------------------------- canvas

        float PixelsPerMeter => PixelsPerMeterAtZoom1 * _zoom;

        Vector2 Origin(Rect canvas) => new Vector2(canvas.center.x - canvas.width * 0.12f, canvas.yMax - 30f);

        Vector2 ToScreen(Rect canvas, float xCm, float yCm)
        {
            var o = Origin(canvas);
            return new Vector2(o.x + xCm / 100f * PixelsPerMeter, o.y - yCm / 100f * PixelsPerMeter);
        }

        Vector2 ToCm(Rect canvas, Vector2 screen)
        {
            var o = Origin(canvas);
            return new Vector2((screen.x - o.x) / PixelsPerMeter * 100f, (o.y - screen.y) / PixelsPerMeter * 100f);
        }

        Rect ScreenRect(Rect canvas, RectCm b)
        {
            var bl = ToScreen(canvas, b.left, b.bottom);
            var tr = ToScreen(canvas, b.right, b.top);
            return Rect.MinMaxRect(bl.x, tr.y, tr.x, bl.y);
        }

        void DrawCanvas(Rect canvas)
        {
            var move = Move;
            EditorGUI.DrawRect(canvas, new Color(0.13f, 0.14f, 0.16f));
            GUI.BeginClip(canvas);
            var local = new Rect(0, 0, canvas.width, canvas.height);

            DrawGrid(local);
            DrawPose(local, move);

            // Body hurtbox for the move's posture.
            var body = move.posture == Posture.Crouching ? _character.crouchHurtbox
                     : move.posture == Posture.Airborne ? _character.airHurtbox
                     : _character.standHurtbox;
            DrawBox(local, body, new Color(0.3f, 0.55f, 1f, 0.5f), false, "body");

            for (int i = 0; i < move.hurtboxes.Length; i++)
            {
                var k = move.hurtboxes[i];
                bool on = _frame >= k.from && _frame <= k.to;
                if (on || IsSelected(BoxKind.Hurt, i))
                    DrawBox(local, k.box, new Color(0.3f, 0.55f, 1f, on ? 1f : 0.35f), IsSelected(BoxKind.Hurt, i), $"hurt {k.from}-{k.to}");
            }
            for (int i = 0; i < move.hits.Length; i++)
            {
                var h = move.hits[i];
                bool on = _frame >= h.from && _frame <= h.to;
                if (on || IsSelected(BoxKind.Hit, i))
                    DrawBox(local, h.box, new Color(1f, 0.25f, 0.25f, on ? 1f : 0.35f), IsSelected(BoxKind.Hit, i), $"hit {h.from}-{h.to}");
            }
            if (move.throwData != null && move.throwData.enabled)
            {
                bool on = _frame >= move.startup && _frame < move.startup + move.active;
                DrawBox(local, move.throwData.range, new Color(1f, 0.3f, 1f, on ? 1f : 0.35f), IsSelected(BoxKind.Throw, 0), "throw");
            }
            if (move.projectile != null && move.projectile.enabled && _frame >= move.startup)
            {
                var p = move.projectile;
                float travelled = (_frame - move.startup) * p.speedCm;
                var b = p.box;
                DrawBox(local, new RectCm(b.left + p.offsetXCm + travelled, b.right + p.offsetXCm + travelled,
                    b.bottom + p.offsetYCm, b.top + p.offsetYCm), new Color(1f, 0.5f, 0.1f), false, "projectile");
            }

            HandleCanvasMouse(local, move);
            GUI.EndClip();
        }

        void DrawGrid(Rect local)
        {
            var o = Origin(local);
            Handles.color = new Color(1f, 1f, 1f, 0.06f);
            for (int cm = -300; cm <= 300; cm += 25)
            {
                float x = o.x + cm / 100f * PixelsPerMeter;
                Handles.DrawLine(new Vector3(x, 0), new Vector3(x, local.height));
            }
            for (int cm = 0; cm <= 300; cm += 25)
            {
                float y = o.y - cm / 100f * PixelsPerMeter;
                Handles.DrawLine(new Vector3(0, y), new Vector3(local.width, y));
            }
            Handles.color = new Color(1f, 1f, 1f, 0.5f);
            Handles.DrawLine(new Vector3(0, o.y), new Vector3(local.width, o.y));
            Handles.DrawLine(new Vector3(o.x, o.y + 8), new Vector3(o.x, o.y - 8));
        }

        void DrawPose(Rect local, MoveData move)
        {
            if (_modelPrefab == null) return;
            _preview ??= new MovePosePreview(_modelPrefab);
            float clipTime = 0f;
            AnimationClip clip = null;
            if (_animations != null && _animations.TryGet(move.id, out var entry))
            {
                clip = entry.clip;
                // Same retiming as in a fight, so the boxes are drawn over the pose the player sees.
                clipTime = entry.HasStrikeMarkers
                    ? (float)FighterAnimator.StrikePhaseFrame(_frame - 1, move.startup, move.active, move.TotalFrames,
                                                              entry.strikeStart, entry.strikeEnd, clip.length * 60.0, !entry.holdStrike) / 60f
                    : (_frame - 1) / (float)Mathf.Max(1, move.TotalFrames) * clip.length;
            }
            else if (_animations != null && _animations.TryGet(FighterAnimationSet.Keys.Idle, out var idle))
            {
                clip = idle.clip;
            }
            var o = Origin(local);
            var tex = _preview.Render(local, clip, clipTime, o, PixelsPerMeter, move.posture == Posture.Crouching);
            if (tex != null) GUI.DrawTexture(local, tex, ScaleMode.StretchToFill, true);
        }

        void DrawBox(Rect local, RectCm b, Color color, bool selected, string label)
        {
            var r = ScreenRect(local, b);
            var fill = color;
            fill.a *= 0.18f;
            Handles.DrawSolidRectangleWithOutline(r, fill, color);
            if (selected)
            {
                Handles.DrawSolidRectangleWithOutline(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), Color.clear, Color.white);
                foreach (var h in EdgeHandles(r)) EditorGUI.DrawRect(h, Color.white);
            }
            // Hurt labels sit at the bottom so they don't collide with hitbox labels.
            float labelY = label.StartsWith("hurt") ? r.yMax - 16 : r.y;
            GUI.Label(new Rect(r.x + 2, labelY, 160, 16), label, EditorStyles.miniLabel);
        }

        static Rect[] EdgeHandles(Rect r) => new[]
        {
            new Rect(r.xMin - 3, r.center.y - 6, 6, 12),
            new Rect(r.xMax - 3, r.center.y - 6, 6, 12),
            new Rect(r.center.x - 6, r.yMax - 3, 12, 6),
            new Rect(r.center.x - 6, r.yMin - 3, 12, 6),
        };

        // ---------------------------------------------------------------- picking and dragging

        bool IsSelected(BoxKind kind, int index) => _selected.Kind == kind && _selected.Index == index;

        void HandleCanvasMouse(Rect local, MoveData move)
        {
            var e = Event.current;
            if (e.type == EventType.ScrollWheel)
            {
                _zoom = Mathf.Clamp(_zoom - e.delta.y * 0.05f, 0.5f, 3f);
                e.Use();
                Repaint();
                return;
            }
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                // Handles of the selected box first, then any visible box (topmost: hit, hurt, throw).
                if (_selected.Valid)
                {
                    var r = ScreenRect(local, GetBox(move, _selected));
                    var handles = EdgeHandles(r);
                    for (int i = 0; i < 4; i++)
                        if (handles[i].Contains(e.mousePosition)) { BeginDrag(i, e, move); return; }
                    if (r.Contains(e.mousePosition)) { BeginDrag(4, e, move); return; }
                }
                var hit = Pick(local, move, e.mousePosition);
                _selected = hit;
                if (hit.Valid) BeginDrag(4, e, move);
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.MouseDrag && _dragHandle >= 0 && _selected.Valid)
            {
                var delta = ToCm(local, e.mousePosition) - ToCm(local, _dragStartMouse);
                float dx = Mathf.Round(delta.x), dy = Mathf.Round(delta.y); // snap to whole centimetres
                var b = _dragStartBox;
                switch (_dragHandle)
                {
                    case 0: b.left = Mathf.Min(b.left + dx, b.right - 1); break;
                    case 1: b.right = Mathf.Max(b.right + dx, b.left + 1); break;
                    case 2: b.bottom = Mathf.Min(b.bottom + dy, b.top - 1); break;
                    case 3: b.top = Mathf.Max(b.top + dy, b.bottom + 1); break;
                    default: b.left += dx; b.right += dx; b.bottom += dy; b.top += dy; break;
                }
                SetBox(move, _selected, b, "Edit box");
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.MouseUp && _dragHandle >= 0)
            {
                _dragHandle = -1;
                e.Use();
            }
        }

        void BeginDrag(int handle, Event e, MoveData move)
        {
            _dragHandle = handle;
            _dragStartMouse = e.mousePosition;
            _dragStartBox = GetBox(move, _selected);
            Undo.RecordObject(move, "Edit box");
            e.Use();
        }

        BoxSelection Pick(Rect local, MoveData move, Vector2 mouse)
        {
            for (int i = 0; i < move.hits.Length; i++)
                if (_frame >= move.hits[i].from && _frame <= move.hits[i].to && ScreenRect(local, move.hits[i].box).Contains(mouse))
                    return new BoxSelection { Kind = BoxKind.Hit, Index = i };
            for (int i = 0; i < move.hurtboxes.Length; i++)
                if (_frame >= move.hurtboxes[i].from && _frame <= move.hurtboxes[i].to && ScreenRect(local, move.hurtboxes[i].box).Contains(mouse))
                    return new BoxSelection { Kind = BoxKind.Hurt, Index = i };
            if (move.throwData != null && move.throwData.enabled && ScreenRect(local, move.throwData.range).Contains(mouse))
                return new BoxSelection { Kind = BoxKind.Throw };
            return default;
        }

        static RectCm GetBox(MoveData m, BoxSelection s)
        {
            switch (s.Kind)
            {
                case BoxKind.Hit: return m.hits[s.Index].box;
                case BoxKind.Hurt: return m.hurtboxes[s.Index].box;
                case BoxKind.Throw: return m.throwData.range;
                default: return default;
            }
        }

        static void SetBox(MoveData m, BoxSelection s, RectCm box, string undo)
        {
            Undo.RecordObject(m, undo);
            switch (s.Kind)
            {
                case BoxKind.Hit: m.hits[s.Index].box = box; break;
                case BoxKind.Hurt: m.hurtboxes[s.Index].box = box; break;
                case BoxKind.Throw: m.throwData.range = box; break;
            }
            EditorUtility.SetDirty(m);
        }

        // ---------------------------------------------------------------- selected box fields

        void DrawSelectedInspector()
        {
            var move = Move;
            if (!_selected.Valid || move == null) return;
            EditorGUI.BeginChangeCheck();
            var box = GetBox(move, _selected);
            int from = 0, to = 0;
            if (_selected.Kind == BoxKind.Hit) { from = move.hits[_selected.Index].from; to = move.hits[_selected.Index].to; }
            if (_selected.Kind == BoxKind.Hurt) { from = move.hurtboxes[_selected.Index].from; to = move.hurtboxes[_selected.Index].to; }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(_selected.Kind.ToString(), EditorStyles.boldLabel, GUILayout.Width(50));
                EditorGUIUtility.labelWidth = 40;
                box.left = EditorGUILayout.FloatField("left", box.left);
                box.right = EditorGUILayout.FloatField("right", box.right);
                box.bottom = EditorGUILayout.FloatField("bottom", box.bottom);
                box.top = EditorGUILayout.FloatField("top", box.top);
                if (_selected.Kind != BoxKind.Throw)
                {
                    from = EditorGUILayout.IntField("from", from);
                    to = EditorGUILayout.IntField("to", to);
                }
                EditorGUIUtility.labelWidth = 0;
            }
            if (!EditorGUI.EndChangeCheck()) return;

            SetBox(move, _selected, box, "Edit box");
            if (_selected.Kind == BoxKind.Hit) { move.hits[_selected.Index].from = from; move.hits[_selected.Index].to = to; }
            if (_selected.Kind == BoxKind.Hurt) { move.hurtboxes[_selected.Index].from = from; move.hurtboxes[_selected.Index].to = to; }
            EditorUtility.SetDirty(move);
        }

        // ---------------------------------------------------------------- add / delete

        void AddHitbox(MoveData move)
        {
            Undo.RecordObject(move, "Add hitbox");
            var list = new List<HitData>(move.hits);
            var h = list.Count > 0 ? list[list.Count - 1] : new HitData { damage = 500, hitstop = 10, pushbackCm = 25, blockPushbackCm = 30 };
            h.from = h.to = _frame;
            h.box = new RectCm(20, 80, 100, 140);
            list.Add(h);
            move.hits = list.ToArray();
            _selected = new BoxSelection { Kind = BoxKind.Hit, Index = list.Count - 1 };
            EditorUtility.SetDirty(move);
        }

        void AddHurtbox(MoveData move)
        {
            Undo.RecordObject(move, "Add hurtbox");
            var list = new List<BoxKeyData>(move.hurtboxes) { new BoxKeyData { from = _frame, to = _frame, box = new RectCm(20, 60, 100, 130) } };
            move.hurtboxes = list.ToArray();
            _selected = new BoxSelection { Kind = BoxKind.Hurt, Index = list.Count - 1 };
            EditorUtility.SetDirty(move);
        }

        void DeleteSelected(MoveData move)
        {
            Undo.RecordObject(move, "Delete box");
            if (_selected.Kind == BoxKind.Hit)
            {
                var list = new List<HitData>(move.hits);
                list.RemoveAt(_selected.Index);
                move.hits = list.ToArray();
            }
            else if (_selected.Kind == BoxKind.Hurt)
            {
                var list = new List<BoxKeyData>(move.hurtboxes);
                list.RemoveAt(_selected.Index);
                move.hurtboxes = list.ToArray();
            }
            _selected = default;
            EditorUtility.SetDirty(move);
        }

        void HandleKeys()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown || Move == null || EditorGUIUtility.editingTextField) return;
            if (e.keyCode == KeyCode.RightArrow || e.keyCode == KeyCode.Period) { _frame = Mathf.Min(Move.TotalFrames, _frame + 1); e.Use(); }
            else if (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.Comma) { _frame = Mathf.Max(1, _frame - 1); e.Use(); }
            else if (e.keyCode == KeyCode.Space) { _playing = !_playing; e.Use(); }
            else if (e.keyCode == KeyCode.Delete && _selected.Valid && _selected.Kind != BoxKind.Throw) { DeleteSelected(Move); e.Use(); }
            Repaint();
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>What the baker would reject, as the sim sees it (derived stun included).</summary>
        public static List<string> Validate(MoveData move)
        {
            try
            {
                var def = move.Bake();
                FrameData.DeriveStun(def);
                return FrameData.Validate(def);
            }
            catch (System.Exception ex)
            {
                return new List<string> { ex.Message };
            }
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        static void SavePref(string key, Object o) =>
            EditorPrefs.SetString("ConceptHaus.MoveEditor." + key, o != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(o)) : "");

        static T LoadPref<T>(string key) where T : Object
        {
            string guid = EditorPrefs.GetString("ConceptHaus.MoveEditor." + key, "");
            return string.IsNullOrEmpty(guid) ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
        }
    }
}

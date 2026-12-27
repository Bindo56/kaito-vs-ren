using System.Collections.Generic;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Stage;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Shows a <see cref="FinisherFilm"/> with the two fighters of the match: gives them the flat inked look and places them, and
    /// runs the paint, the crystals and the pieces. Call <see cref="Show"/> for every picture; <see cref="Clear"/> puts everything
    /// back as it was in the fight.
    /// </summary>
    public sealed class FinisherStage
    {
        static readonly int KindId = Shader.PropertyToID("_Kind"), LevelId = Shader.PropertyToID("_Level"), BaseId = Shader.PropertyToID("_Base"), CrackId = Shader.PropertyToID("_Crack"),
            GlowId = Shader.PropertyToID("_Glow"), MovesId = Shader.PropertyToID("_Moves"), ClockId = Shader.PropertyToID("_Clock"), FallId = Shader.PropertyToID("_Fall"),
            ShrinkId = Shader.PropertyToID("_Shrink"), CutId = Shader.PropertyToID("_Cut"), LineId = Shader.PropertyToID("_Line"),
            MapId = Shader.PropertyToID("_BaseMap"), TintId = Shader.PropertyToID("_BaseColor");

        /// <summary>A fighter in the inked look, with everything needed to give the own one back.</summary>
        sealed class Body
        {
            public FighterView View;
            public readonly List<(Renderer renderer, Material[] own)> Parts = new List<(Renderer, Material[])>();
            public readonly Dictionary<Material, Material> Inked = new Dictionary<Material, Material>();
            public bool Hidden;

            public void Hide(bool on)
            {
                if (Hidden == on) return;
                Hidden = on;
                foreach (var (renderer, _) in Parts) if (renderer != null) renderer.forceRenderingOff = on;
            }

            public void Set(in FinisherFilm.Look look, float feet)
            {
                foreach (var m in Inked.Values)
                {
                    m.SetFloat(KindId, (float)look.Kind);
                    m.SetFloat(LevelId, look.Level);
                    m.SetFloat(CrackId, look.Crack);
                    m.SetFloat(GlowId, look.Glow);
                    m.SetFloat(BaseId, feet);
                }
            }
        }

        FinisherFilm _film;
        bool _mirror;
        Body _winner, _loser;
        readonly FinisherPieces _pieces = new FinisherPieces();
        GameObject _broken;
        readonly List<Material> _brokenLook = new List<Material>();
        GameObject[] _ice;
        Material[] _iceLook;
        readonly List<(VfxEffect effect, IntroPaint paint)> _paint = new List<(VfxEffect, IntroPaint)>();
        SoundCues _sounds;
        int _cue;
        float _last;
        bool _splashed;
        PaintColors _colours, _spilt;

        public bool Shown => _film != null;

        /// <summary>Glass over the eyes and the like: it has no place in a drawing.</summary>
        public static bool SeeThrough(Material m) => m != null && m.renderQueue > (int)UnityEngine.Rendering.RenderQueue.AlphaTest + 50;

        /// <summary>One picture of the film. <paramref name="mirror"/>: the winner stands on the right.</summary>
        public void Show(FinisherFilm film, float t, bool mirror, FighterView winner, FighterView loser, string winnerName, string loserName, FightCamera camera, VfxSpawner vfx)
        {
            if (film == null || winner == null || loser == null) return;
            if (_film != film || _mirror != mirror || _winner.View != winner || t + 0.3f < _last) Begin(film, mirror, winner, loser, winnerName, loserName, vfx);
            _last = t;
            var shot = film.Shots[film.Index(t)];
            var street = InkStreet.Current;
            if (street != null)
            {
                street.TramWaits = true;
                street.Show(shot.Mood);
                street.Negative(shot.Negative, new Vector3(0f, 1f, 0f));
            }

            Pose(_winner, film, t, true, film.WinnerLook(t));
            var look = film.LoserLook(t);
            bool broken = t >= film.BreakAt;
            Pose(_loser, film, t, false, look);
            if (t >= film.StillAt && !broken && !_pieces.Started && film.Index(t) == film.Index(film.BreakAt - 0.01f)) Cut();
            if (broken && !_pieces.Started) { PoseAt(_loser, film, film.BreakAt - 0.01f); Cut(); Pose(_loser, film, t, false, look); }
            Break(t, broken);
            if (broken && !_splashed)
            {
                _splashed = true;
                if (film.LeavesColour && street != null) street.Strike(loser.transform.position + Vector3.up, 1f, mirror ? -1f : 1f, _spilt.main, _spilt.second);
            }
            Crystals(t);
            Paint(t, vfx);
            _sounds.Follow(t, mirror);

            if (camera == null) return;
            film.Camera(t, mirror, out var at, out var turn, out float lens);
            camera.SetOverride(at, turn, lens);
        }

        void Begin(FinisherFilm film, bool mirror, FighterView winner, FighterView loser, string winnerName, string loserName, VfxSpawner vfx)
        {
            Clear();
            var ink = vfx != null && vfx.Library != null ? vfx.Library.FinisherBody : null;
            _film = film;
            _sounds = new SoundCues(SoundArea.Finishers, film.Cues());
            _mirror = mirror;
            _winner = Ink(winner, ink);
            _loser = Ink(loser, ink);
            var palette = vfx != null && vfx.Library != null ? vfx.Library.Palette : null;
            if (palette != null)
            {
                _colours = palette.For(winnerName);
                _spilt = palette.For(loserName);
            }
            foreach (var view in new[] { winner, loser }) view.RenderStaged(new Vector3(0f, -30f, 0f), 180f, FighterAnimationSet.Keys.Idle, null, 0f); // also who is not in the first shot has to be drawn as a fighter
            _ice = new GameObject[film.Ice.Length];
            _iceLook = new Material[film.Ice.Length];
            if (ink == null) return;
            for (int i = 0; i < _ice.Length; i++)
            {
                _iceLook[i] = new Material(ink) { name = "Crystals (instance)" };
                _iceLook[i].SetFloat(KindId, (float)FinisherFilm.Kind.Ice);
                _iceLook[i].SetFloat(LevelId, 99f);
                _iceLook[i].SetFloat(MovesId, 2f);
                _iceLook[i].SetFloat(LineId, 0.006f);
                _ice[i] = Thing("Crystals", FinisherPieces.Grow(film.Ice[i], mirror), _iceLook[i]);
                _ice[i].SetActive(false);
            }
        }

        static GameObject Thing(string name, Mesh mesh, params Material[] look)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = look;
            return go;
        }

        /// <summary>
        /// A small piece in the inked look, to be drawn out of sight before the first finisher: the first picture ever drawn with the
        /// shader has none of the values of its material yet, and showed both fighters in flat blue.
        /// </summary>
        public static GameObject Swatch(Material ink, Vector3 at)
        {
            if (ink == null) return null;
            var mesh = new Mesh
            {
                name = "Swatch",
                vertices = new[] { Vector3.zero, Vector3.up, Vector3.right },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.right },
                triangles = new[] { 0, 1, 2 },
            };
            var go = Thing("Inked Swatch", mesh, new Material(ink) { name = "Swatch (instance)" });
            go.transform.position = at;
            return go;
        }

        public static void Discard(GameObject swatch)
        {
            if (swatch == null) return;
            Object.Destroy(swatch.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(swatch.GetComponent<MeshRenderer>().sharedMaterial);
            Object.Destroy(swatch);
        }

        static Body Ink(FighterView view, Material ink)
        {
            var body = new Body { View = view };
            var block = new MaterialPropertyBlock();
            if (view.TryGetComponent<FighterTint>(out var tint)) tint.Clear(); // the paint of the last hits
            if (view.Model == null || ink == null) return body;
            foreach (var r in view.Model.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || r.GetComponentInParent<VfxEffect>() != null) continue;
                var own = r.sharedMaterials;
                var inked = new Material[own.Length];
                for (int i = 0; i < own.Length; i++)
                {
                    if (own[i] == null) continue;
                    if (body.Inked.TryGetValue(own[i], out inked[i])) continue;
                    body.Inked[own[i]] = inked[i] = Inked(own[i], ink);
                    r.GetPropertyBlock(block, i); // the second of two the same has a tint of his own
                    if (block.HasColor(TintId)) inked[i].SetColor(TintId, block.GetColor(TintId));
                }
                body.Parts.Add((r, own));
                r.sharedMaterials = inked;
            }
            return body;
        }

        static Material Inked(Material own, Material ink)
        {
            var m = new Material(ink) { name = own.name + " (inked)" };
            if (own.HasProperty(MapId))
            {
                m.SetTexture(MapId, own.GetTexture(MapId));
                m.SetTextureScale(MapId, own.GetTextureScale(MapId));
                m.SetTextureOffset(MapId, own.GetTextureOffset(MapId));
            }
            if (own.HasProperty(TintId)) m.SetColor(TintId, own.GetColor(TintId));
            m.SetFloat(CutId, SeeThrough(own) ? 1f : 0f);
            return m;
        }

        void Pose(Body body, FinisherFilm film, float t, bool winner, in FinisherFilm.Look look)
        {
            bool there = film.Fighter(t, winner, _mirror, out var p, out float tall);
            body.Hide(!there || look.Hidden);
            if (!there) return;
            body.View.RenderStaged(p);
            if (tall < 1f) body.View.transform.localScale = Vector3.Scale(body.View.transform.localScale, new Vector3(1f, tall, 1f));
            body.Set(look, p.Feet.y);
        }

        void PoseAt(Body body, FinisherFilm film, float t)
        {
            if (film.Fighter(t, false, _mirror, out var p, out _)) body.View.RenderStaged(p);
        }

        void Cut() => _pieces.Begin(_loser.Parts, _loser.View.transform.position, _mirror ? -1f : 1f, _film.Break);

        void Break(float t, bool broken)
        {
            if (_broken == null)
            {
                var mesh = _pieces.Take(broken);
                if (mesh == null) return;
                float feet = _loser.View.transform.position.y;
                foreach (var own in _pieces.Own)
                {
                    var m = own != null && _loser.Inked.TryGetValue(own, out var inked) ? new Material(inked) : new Material(AnyInk());
                    var how = _film.Break;
                    m.SetFloat(KindId, (float)how.Kind);
                    m.SetFloat(LevelId, how.Kind == FinisherFilm.Kind.Colours ? -10f : 99f);
                    m.SetFloat(BaseId, feet);
                    m.SetFloat(CrackId, 0f);
                    m.SetFloat(GlowId, 1.4f);
                    m.SetFloat(MovesId, 1f);
                    m.SetFloat(FallId, how.Gravity);
                    m.SetVector(ShrinkId, how.Shrink);
                    m.SetFloat(LineId, 0.006f);
                    _brokenLook.Add(m);
                }
                _broken = Thing("Pieces", mesh, _brokenLook.ToArray());
            }
            if (_broken.activeSelf != broken) _broken.SetActive(broken);
            if (!broken) return;
            float clock = _film.PiecesAt(t);
            foreach (var m in _brokenLook) m.SetFloat(ClockId, clock);
        }

        Material AnyInk()
        {
            foreach (var m in _loser.Inked.Values) return m;
            return null;
        }

        void Crystals(float t)
        {
            for (int i = 0; i < _ice.Length; i++)
            {
                if (_ice[i] == null) continue;
                var ice = _film.Ice[i];
                bool on = t >= ice.From && t * FinisherFilm.Fps < ice.Gone;
                if (_ice[i].activeSelf != on) _ice[i].SetActive(on);
                if (on) _iceLook[i].SetFloat(ClockId, t - ice.From);
            }
        }

        void Paint(float t, VfxSpawner vfx)
        {
            for (int i = _paint.Count - 1; i >= 0; i--)
            {
                if (t < _paint[i].paint.To) continue;
                _paint[i].effect.Cut();
                _paint.RemoveAt(i);
            }
            var all = _film.Paint;
            if (vfx == null) return;
            for (; _cue < all.Length && t >= all[_cue].From; _cue++)
            {
                var paint = all[_cue];
                if (t >= paint.To) continue;
                var fx = vfx.Spawn(paint.Id, _mirror ? Vector3.Scale(paint.At, new Vector3(-1f, 1f, 1f)) : paint.At, paint.Left != _mirror, silent: true); // the film has its own sounds
                if (fx == null) continue;
                fx.transform.localScale = Vector3.Scale(fx.transform.localScale, new Vector3(paint.Size, paint.Turned ? -paint.Size : paint.Size, paint.Size));
                fx.SetColors(_colours);
                fx.Advance(Mathf.Max(0f, t - paint.From) + paint.Into);
                _paint.Add((fx, paint));
            }
        }

        /// <summary>Gives the fighters, the street and the camera back.</summary>
        public void Clear(FightCamera camera = null)
        {
            if (_film == null) return;
            _film = null;
            _sounds.Stop(0.15f);
            _cue = 0;
            _last = 0f;
            _splashed = false;
            foreach (var (effect, _) in _paint) if (effect != null) effect.Cut();
            _paint.Clear();
            foreach (var body in new[] { _winner, _loser })
            {
                body.Hide(false);
                foreach (var (renderer, own) in body.Parts) if (renderer != null) renderer.sharedMaterials = own;
                foreach (var m in body.Inked.Values) Object.Destroy(m);
            }
            if (_broken != null) Object.Destroy(_broken);
            _broken = null;
            foreach (var m in _brokenLook) Object.Destroy(m);
            _brokenLook.Clear();
            _pieces.Clear();
            for (int i = 0; i < _ice.Length; i++)
            {
                if (_ice[i] == null) continue;
                Object.Destroy(_ice[i].GetComponent<MeshFilter>().sharedMesh);
                Object.Destroy(_ice[i]);
                Object.Destroy(_iceLook[i]);
            }
            if (InkStreet.Current != null)
            {
                InkStreet.Current.TramWaits = false;
                InkStreet.Current.Show(InkStreet.Mood.Fight);
                InkStreet.Current.Negative(false);
                InkStreet.Current.Clean(true);
            }
            if (camera != null) camera.ClearOverride();
        }
    }
}

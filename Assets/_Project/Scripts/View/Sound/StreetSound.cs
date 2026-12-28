using ConceptHaus.Fighting.View.Stage;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// What the ink street sounds like: the air and the people, the shops, the tram that comes past, signs that rattle after a hard hit,
    /// birds, and a crowd that gets louder as the fight does. It only listens to what <see cref="InkStreet"/> shows.
    /// </summary>
    public sealed class StreetSound
    {
        const float TramHeard = 30f, FadeIn = 1.2f, FirstShop = 6f;

        SoundHandle _air, _crowd, _shops, _tram;
        bool _on, _tramRang, _tramRuns;
        float _loud, _nextShop = FirstShop, _clock, _cheered = -10f, _lastBurst = 1000f, _rattled = -10f;

        const int ShopChance = 11, SideChance = 12;
        int _rung; // sounds with a place of their own since the street was last silent

        /// <summary>From the left to the right by chance.</summary>
        float Side(float widest) => MatchChance.Range(-widest, widest, SideChance, _rung++);

        /// <param name="share">How much of the street is heard: 1 in a fight, less in an entrance or behind a menu, 0 for silence.</param>
        public void Picture(InkStreet street, float share, float seconds)
        {
            if (street == null || street.Shown == InkStreet.Mood.Away) share = 0f;
            else if (street.IsNegative) share *= 0.25f; // a super holds the whole street's breath
            _loud = Mathf.MoveTowards(_loud, share, seconds / (share < _loud ? 0.25f : FadeIn));
            if (_loud <= 0f && share <= 0f)
            {
                if (_on) Leave();
                return;
            }
            if (!_on)
            {
                _clock = 0f;
                _nextShop = FirstShop;
                _cheered = _rattled = -10f;
                _rung = _shopsRung = 0;
            }
            _on = true;
            _clock += seconds;
            Keep(ref _air, "Air", _loud);
            Keep(ref _shops, "Shops", _loud);
            float cheer = street.Cheer;
            Keep(ref _crowd, "Crowd", _loud * Mathf.Lerp(0.35f, 1f, cheer));
            if (cheer > 0.62f && _clock - _cheered > 5f)
            {
                _cheered = _clock;
                GameSound.Play(SoundArea.Street, "Cheer", _loud * Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.62f, 1f, cheer)), Side(0.3f));
            }
            if (street.SinceBurst < _lastBurst && street.SinceBurst < 0.5f) GameSound.Play(SoundArea.Street, "Birds", _loud, Side(0.4f));
            _lastBurst = street.SinceBurst;
            if (street.Rattle > 0.6f && _clock - _rattled > 1.5f)
            {
                _rattled = _clock;
                GameSound.Play(SoundArea.Street, "Rattle", _loud * street.Rattle, Side(0.5f));
            }
            Shops();
            Tram(street);
        }

        int _shopsRung;

        /// <summary>Now and then something from one of the shops: a wind chime, a door bell, a shutter.</summary>
        void Shops()
        {
            if (_clock < _nextShop) return;
            int n = _shopsRung++;
            _nextShop += MatchChance.Range(5f, 11f, ShopChance, n, 0);
            GameSound.Play(SoundArea.Street, "Shop", _loud * MatchChance.Range(0.5f, 1f, ShopChance, n, 1), MatchChance.Range(-0.6f, 0.6f, ShopChance, n, 2));
        }

        void Tram(InkStreet street)
        {
            if (!(street.TramAt is float x))
            {
                if (_tramRuns) _tram.Stop(0.6f);
                _tramRuns = _tramRang = false;
                return;
            }
            if (!_tramRuns)
            {
                _tramRuns = true;
                _tram = GameSound.Play(SoundArea.Street, "Tram", 0f);
            }
            if (!_tramRang && x > -17f)
            {
                _tramRang = true;
                GameSound.Play(SoundArea.Street, "Tram_Bell", _loud, -0.55f);
            }
            // the car is some 12 m long and its front stands at x
            float middle = x - 6f, near = 1f - Mathf.Clamp01(Mathf.Abs(middle) / TramHeard);
            _tram.SetVolume(_loud * near * near);
            _tram.SetPan(Mathf.Clamp(middle / 14f, -0.8f, 0.8f));
            _tram.SetPitch(middle < 0f ? 1.03f : 0.97f);
        }

        static void Keep(ref SoundHandle loop, string id, float volume)
        {
            if (!loop.IsPlaying) loop = GameSound.Play(SoundArea.Street, id, volume);
            loop.SetVolume(volume);
        }

        void Leave()
        {
            _on = _tramRuns = _tramRang = false;
            _air.Stop();
            _crowd.Stop();
            _shops.Stop();
            _tram.Stop();
        }
    }
}

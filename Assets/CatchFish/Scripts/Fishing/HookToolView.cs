using UnityEngine;

/// <summary>Small hook-mounted motor, retracting bit and a single-use electric fan on the fishing line.</summary>
internal sealed class HookToolView
{
    private readonly Hook _hook;
    private readonly HookTools _tools;
    private readonly SpriteRenderer _motor;
    private readonly SpriteRenderer _bit;
    private readonly Sprite[] _frames;
    private readonly SpriteRenderer[] _bubbles;
    private readonly SpriteRenderer _fan;
    private readonly SpriteRenderer _light;
    private readonly SpriteRenderer[] _smoke;
    private readonly AudioSource _drillSound;
    private readonly AudioSource _zap;
    private float _discharged = float.NegativeInfinity;
    private bool _running;

    public HookToolView(Hook hook, HookTools tools, EquipmentArt art)
    {
        _tools = tools;
        _hook = hook;
        if (tools.Drill.Value > 0f)
        {
            _motor = Part(tools.Drill.Title, art.Get(tools.Drill.Id + "-head"), 0.39f);
            _motor.transform.localPosition = new Vector2(-0.09f, 0.18f);
            _frames = new[] { art.Get("bit-0"), art.Get("bit-1") };
            _bit = Part("Bit", _frames[0], 0.28f);
            _bit.transform.localPosition = new Vector2(0f, -0.13f);
            _bit.enabled = false;
            _drillSound = Sound(_motor, art.Sound("drill"));
            _drillSound.loop = true;
            _bubbles = new SpriteRenderer[10];
            for (var i = 0; i < _bubbles.Length; i++)
            {
                _bubbles[i] = Part("Bubble", art.Get("bubble"), 0.055f + i % 3 * 0.027f);
                _bubbles[i].enabled = false;
            }
        }

        if (tools.FanReady)
        {
            _fan = Part(tools.Fan.Title, art.Get(tools.Fan.Id), 0.54f);
            _light = Shapes.CreateBlock("Charge", Color.green, new Vector2(0.13f, 0.09f), _fan.transform, 7);
            _light.transform.localPosition = new Vector2(0.135f, -0.43f);
            _zap = Sound(_fan, art.Sound(tools.Fan.Id));
            _smoke = new SpriteRenderer[5];
            for (var i = 0; i < _smoke.Length; i++)
            {
                _smoke[i] = Shapes.CreateBlock("Smoke", Color.gray, Vector2.one, _fan.transform, 6);
                _smoke[i].enabled = false;
            }
            PlaceFan();
        }
    }

    private SpriteRenderer Part(string name, Sprite sprite, float width)
    {
        var renderer = Shapes.CreateBlock(name, Color.white, Vector2.one * (width / sprite.bounds.size.x),
            _hook.transform, 5);
        renderer.sprite = sprite;
        return renderer;
    }

    private static AudioSource Sound(SpriteRenderer part, AudioClip clip)
    {
        var audio = part.gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.volume = 0.42f;
        audio.clip = clip;
        return audio;
    }

    public void Show(bool descending, bool drilling)
    {
        if (_motor != null) Spin(descending && drilling);
        if (_fan != null) PlaceFan();
    }

    private void Spin(bool powered)
    {
        if (powered != _running)
        {
            _running = powered;
            if (powered) _drillSound.Play();
            else _drillSound.Stop();
            _bit.enabled = powered;
            foreach (var bubble in _bubbles) bubble.enabled = powered;
            _motor.transform.localPosition = new Vector2(-0.09f, 0.18f);
        }
        if (!powered) return;

        _bit.sprite = _frames[(int)(Time.time * 28f) % 2];
        _motor.transform.localPosition = new Vector2(Mathf.Sin(Time.time * 87f) * 0.018f, 0.18f);
        for (var i = 0; i < _bubbles.Length; i++)
        {
            var t = Mathf.Repeat(Time.time * 2.7f + (float)i / _bubbles.Length, 1f);
            var side = i % 2 == 0 ? 1f : -1f;
            _bubbles[i].transform.localPosition = new Vector2(side * (0.15f + 0.26f * t) +
                0.055f * Mathf.Sin(i + 9f * t), t * 1.65f);
            _bubbles[i].color = new Color(1f, 1f, 1f, 1f - t);
        }
    }

    public void Discharge()
    {
        _discharged = Time.time;
        _zap.Play();
        _light.color = new Color32(68, 51, 56, 255);
    }

    private void PlaceFan()
    {
        _fan.transform.position = _hook.FanPosition;
        if (_tools.FanReady) return;
        var age = Time.time - _discharged;
        var flash = age < HookTools.ProtectionSeconds && (int)(age * 21f) % 2 == 0;
        _fan.color = flash ? Color.cyan : Color.gray;
        for (var i = 0; i < _smoke.Length; i++)
        {
            var t = (age - 0.07f * i) / 0.45f;
            var puff = _smoke[i];
            puff.enabled = t >= 0f && t < 1f;
            if (!puff.enabled) continue;
            puff.transform.localPosition = new Vector2(0.32f + Mathf.Sin(t * 5f + i) * 0.25f, t * 2.3f);
            puff.transform.localScale = Vector3.one * (0.12f + t * 0.35f);
            puff.color = new Color(0.68f, 0.75f, 0.83f, 1f - t);
        }
    }
}

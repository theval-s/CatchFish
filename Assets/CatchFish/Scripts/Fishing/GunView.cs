using UnityEngine;

/// <summary>Screen-relative weapon, muzzle flash and spread sight during the airborne phase.</summary>
[DefaultExecutionOrder(100)]
public sealed class GunView : MonoBehaviour
{
    private readonly Transform[] _ticks = new Transform[4];
    private Camera _camera;
    private Transform _body;
    private Transform _flash;
    private Transform _sight;
    private AudioSource _audio;
    private Vector2 _aim = new Vector2(0.5f, 0.6f);
    private float _kick;
    private float _width;
    private float _recoil;
    private static readonly Vector2 Pivot = new Vector2(0.14f, 0.105f);

    public Vector3 AimOrigin => _camera.ViewportToWorldPoint(new Vector3(Pivot.x, Pivot.y, -_camera.transform.position.z));

    public void Init(Camera view, EquipmentItem gun, EquipmentArt art)
    {
        _camera = view;
        var sprite = art.Get(gun.Id);
        var body = Shapes.CreateBlock(gun.Title, Color.white, Vector2.one, transform, 15);
        body.sprite = sprite;
        _body = body.transform;
        _width = sprite.bounds.size.x;
        _recoil = 3f + gun.Damage * 2f;
        _flash = new GameObject("Muzzle").transform;
        _flash.SetParent(_body, false);
        _flash.localPosition = new Vector3(_width * 0.56f, 0.24f, 0f);
        Shapes.CreateBlock("Flame", new Color(1f, 0.46f, 0.08f), new Vector2(0.53f, 0.13f), _flash, 16);
        Shapes.CreateBlock("Core", new Color(1f, 0.94f, 0.51f), new Vector2(0.19f, 0.28f), _flash, 17);
        _sight = new GameObject("Sight").transform;
        _sight.SetParent(transform, false);
        for (var i = 0; i < _ticks.Length; i++)
        {
            var tick = Shapes.CreateBlock("Tick", Color.white, new Vector2(0.13f, 0.04f), _sight, 19);
            _ticks[i] = tick.transform;
            _ticks[i].localRotation = Quaternion.Euler(0, 0, i * 90f);
            Shapes.CreateBlock("Outline", new Color(0.1f, 0.04f, 0.22f), new Vector2(1.3f, 2f), tick.transform, 18);
        }
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.clip = art.Sound(gun.Id);
    }

    public void Aim(Vector2 point, float spread, bool held)
    {
        _sight.gameObject.SetActive(held);
        if (!held)
        {
            return;
        }
        _aim = _camera.WorldToViewportPoint(point);
        _sight.position = point;
        foreach (var tick in _ticks)
        {
            tick.localPosition = tick.localRotation * Vector3.right * (spread + 0.17f);
        }
    }

    public void Fire()
    {
        _kick = 1f;
        _audio.PlayOneShot(_audio.clip, 0.45f);
    }

    public void Hide()
    {
        _body.gameObject.SetActive(false);
        _sight.gameObject.SetActive(false);
        enabled = false;
    }

    private void LateUpdate()
    {
        var width = _camera.orthographicSize * Mathf.Min(0.75f, _camera.aspect) * 2f;
        var angle = Mathf.Atan2(_aim.y - Pivot.y, (_aim.x - Pivot.x) * _camera.aspect) * Mathf.Rad2Deg;
        _body.rotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -12f, 106f) + _recoil * _kick);
        var size = width * Mathf.Clamp(_width * 0.095f, 0.17f, 0.26f);
        _body.localScale = Vector3.one * (size / _width);
        _body.position = AimOrigin + _body.right * (size * (0.18f - 0.09f * _kick));
        if (_sight.gameObject.activeSelf)
        {
            _sight.position = _camera.ViewportToWorldPoint(new Vector3(_aim.x, _aim.y, -_camera.transform.position.z));
        }
        _flash.gameObject.SetActive(_kick > 0.61f);
        _kick = Mathf.MoveTowards(_kick, 0f, Time.deltaTime * 10f);
    }
}

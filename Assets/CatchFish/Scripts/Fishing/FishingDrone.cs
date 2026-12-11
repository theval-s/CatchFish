using System.Collections.Generic;
using UnityEngine;

/// <summary>Patrols above the fishing area and tries to take one high-flying fish per run.</summary>
public class FishingDrone : MonoBehaviour
{
    [SerializeField] private Sprite droneSprite;
    [SerializeField] private Material spriteMaterial;
    [SerializeField] private Material beamMaterial;
    [SerializeField] private float patrolAltitude = 15f;
    [SerializeField] private float captureReach = 1.6f;

    private const float PullSeconds = 0.8f;
    private const float PatrolWidth = 2.3f;
    private const float EmitterOffset = 0.26f;
    private const float DepartureSeconds = 0.62f;
    private const int WispsPerRotor = 4;

    private Transform _body;
    private Transform _beam;
    private readonly SpriteRenderer[] _downwash = new SpriteRenderer[WispsPerRotor * 2];
    private Fish _target;
    private Vector2 _pullStart;
    private float _pullElapsed;
    private bool _attempted;
    private float _departureElapsed = -1f;
    private Vector3 _departureStart;
    private Vector3 _departureEnd;
    private float _departureStartTilt;
    private float _departureTilt;

    public bool IsPulling => _target != null;
    public bool IsDeparting => _departureElapsed >= 0f && _departureElapsed < DepartureSeconds;

    private void Awake()
    {
        var body = new GameObject("Spy drone").AddComponent<SpriteRenderer>();
        body.transform.SetParent(transform, false);
        body.sprite = droneSprite;
        body.sharedMaterial = spriteMaterial;
        body.sortingOrder = 7;
        _body = body.transform;

        for (var i = 0; i < _downwash.Length; i++)
        {
            _downwash[i] = Shapes.CreateBlock("Propeller airflow", Color.clear, Vector2.one, _body, 6);
        }

        var beam = Shapes.CreateBlock("Tractor beam", Color.white, Vector2.one, transform, 1);
        beam.sharedMaterial = beamMaterial;
        _beam = beam.transform;
        _beam.gameObject.SetActive(false);
        _body.position = PatrolPosition();
    }

    private void Update()
    {
        if (IsDeparting)
        {
            AdvanceDeparture(Time.deltaTime);
        }
        else if (_departureElapsed < 0f)
        {
            if (_target == null)
            {
                _body.position = Vector3.MoveTowards(_body.position, PatrolPosition(), 5f * Time.deltaTime);
            }

            _body.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.1f) * 2.4f);
        }

        if (_body.gameObject.activeSelf)
        {
            AnimateDownwash(Time.time);
        }
    }

    private void AdvanceDeparture(float seconds)
    {
        _departureElapsed = Mathf.Min(_departureElapsed + seconds, DepartureSeconds);
        var progress = _departureElapsed / DepartureSeconds;
        _body.position = Vector3.Lerp(_departureStart, _departureEnd, progress * progress);
        var tilt = Mathf.LerpAngle(_departureStartTilt, _departureTilt, Mathf.SmoothStep(0f, 1f, progress));
        _body.rotation = Quaternion.Euler(0f, 0f, tilt);
        if (!IsDeparting)
        {
            _body.gameObject.SetActive(false);
        }
    }

    private void AnimateDownwash(float time)
    {
        var thrust = IsDeparting ? 1.25f : 1f;
        for (var i = 0; i < _downwash.Length; i++)
        {
            var wisp = _downwash[i];
            var rotorX = i < WispsPerRotor ? -0.45f : 0.45f;
            var lane = i % 2 == 0 ? -1f : 1f;
            var progress = Mathf.Repeat(time * 3.2f + i * 0.27f, 1f);
            var spread = lane * Mathf.Lerp(0.046f, 0.14f, progress);
            wisp.transform.localPosition = new Vector3(rotorX + spread, 0.11f - progress * 0.48f * thrust, 0f);
            wisp.transform.localRotation = Quaternion.Euler(0f, 0f, -lane * 13f);
            wisp.transform.localScale = new Vector3(0.021f, Mathf.Lerp(0.058f, 0.115f, progress), 1f);
            var visibility = Mathf.SmoothStep(0f, 1f, progress * 7f) * (1f - progress);
            wisp.color = new Color(0.71f, 0.89f, 1f, visibility * 0.42f);
        }
    }

    public void DepartIfVisible(Camera view)
    {
        var viewport = view.WorldToViewportPoint(_body.position);
        if (viewport.x < -0.05f || viewport.x > 1.05f || viewport.y < -0.03f || viewport.y > 1.03f)
        {
            return;
        }

        EndPull();
        var direction = viewport.x >= 0.5f ? 1f : -1f;
        var halfWidth = view.orthographicSize * view.aspect;
        _departureStart = _body.position;
        _departureEnd = new Vector3(view.transform.position.x + direction * (halfWidth + 1.2f),
            _departureStart.y + 1.4f, _departureStart.z);
        _departureStartTilt = _body.eulerAngles.z;
        _departureTilt = -direction * 14f;
        _departureElapsed = 0f;
    }

    public Fish UpdateCapture(List<Fish> airborne, float seconds)
    {
        if (!_attempted)
        {
            var highest = patrolAltitude - captureReach;
            foreach (var fish in airborne)
            {
                if (fish.State == FishState.Airborne && fish.Position.y >= highest)
                {
                    highest = fish.Position.y;
                    _target = fish;
                }
            }

            if (_target == null)
            {
                return null;
            }

            _attempted = true;
            _pullStart = _target.Position;
            _target.BeginTractorPull();
        }

        // Shots and explosions can rescue the target before it reaches the drone.
        if (_target == null || !airborne.Contains(_target))
        {
            EndPull();
            return null;
        }

        _pullElapsed += seconds;
        var progress = Mathf.Clamp01(_pullElapsed / PullSeconds);
        var body = _body.position;
        body.x = Mathf.MoveTowards(body.x, _pullStart.x, 6f * seconds);
        body.y = Mathf.MoveTowards(body.y, Mathf.Max(patrolAltitude, _pullStart.y + 0.85f), 4f * seconds);
        _body.position = body;
        var emitter = (Vector2)body + Vector2.down * EmitterOffset;
        _target.transform.position = Vector2.Lerp(_pullStart, emitter, Mathf.SmoothStep(0f, 1f, progress));
        _target.SetTractorPullProgress(progress);
        DrawBeam(emitter, _target.Position);
        if (progress < 1f)
        {
            return null;
        }

        var captured = _target;
        EndPull();
        return captured;
    }

    private void EndPull()
    {
        _target = null;
        _beam.gameObject.SetActive(false);
    }

    private Vector3 PatrolPosition()
    {
        var time = Time.time;
        return new Vector3(Mathf.Sin(time * 0.63f + 1f) * PatrolWidth,
            patrolAltitude + Mathf.Sin(time * 2.1f) * 0.12f, 0f);
    }

    private void DrawBeam(Vector2 emitter, Vector2 fish)
    {
        var direction = emitter - fish;
        var length = direction.magnitude;
        var axis = length > 0.001f ? direction / length : Vector2.up;
        const float overhang = 0.34f;
        _beam.position = emitter - axis * ((length + overhang) * 0.5f);
        _beam.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        _beam.localScale = new Vector3(1.35f, length + overhang, 1f);
        _beam.gameObject.SetActive(true);
    }
}

using System;
using UnityEngine;

/// <summary>Shared shop and fishing illustrations. Sprite and sound filenames match equipment ids.</summary>
[CreateAssetMenu(menuName = "CatchFish/Equipment Art")]
public sealed class EquipmentArt : ScriptableObject
{
    [SerializeField] private Sprite[] items;
    [SerializeField] private AudioClip[] sounds;

    public Sprite Get(string id) => Array.Find(items, sprite => sprite != null && sprite.name == id);
    public AudioClip Sound(string id) => Array.Find(sounds, clip => clip != null && clip.name == id);
}

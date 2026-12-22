using System.Collections.Generic;
using UnityEngine;

/// <summary>Maps course IDs from the server to local classroom artwork.</summary>
[CreateAssetMenu(menuName = "CatchFish/School Skin Catalog")]
public class SchoolSkinCatalog : ScriptableObject
{
    [SerializeField] private List<SchoolSkin> skins = new List<SchoolSkin>();

    public SchoolSkin Find(string courseId)
    {
        foreach (var skin in skins)
        {
            if (skin.courseId == courseId)
            {
                return skin;
            }
        }

        return null;
    }
}

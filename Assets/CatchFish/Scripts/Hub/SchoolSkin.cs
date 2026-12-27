using System;
using UnityEngine;

/// <summary>Visual assets for a course in the school configuration.</summary>
[Serializable]
public class SchoolSkin
{
    public string courseId;
    public Sprite teacher;
    public Sprite doorIcon;
    [TextArea] public string boardTopic;
}

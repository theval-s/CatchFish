using System;
using UnityEngine;

/// <summary>Client-only visual assets for a course identified by the server configuration.</summary>
[Serializable]
public class SchoolSkin
{
    public string courseId;
    public Sprite teacher;
    public Sprite doorIcon;
    [TextArea] public string boardTopic;
}

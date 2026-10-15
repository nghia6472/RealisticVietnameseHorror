using UnityEngine;
using UHFPS.Runtime;

public class InvulnerablePlayerHealth : PlayerHealth
{
    public override void OnApplyDamage(int damage, Transform sender = null) { }
}
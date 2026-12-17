using UnityEngine;

namespace FeicuiCampus.Combat
{
    public enum CampusCombatTeam { Player, Civilian }
    public enum CampusCombatWeaponType { Fists, Lime, Orange, Blueberry }

    internal readonly struct CampusCombatDamage
    {
        internal readonly CampusCombatTeam Source;
        internal readonly Vector3 Direction;
        internal readonly float Amount;

        internal CampusCombatDamage(CampusCombatTeam source, Vector3 direction, float amount)
        {
            Source = source;
            Direction = direction.normalized;
            Amount = amount;
        }
    }

    internal readonly struct FestivalKit
    {
        internal readonly string Name;
        internal readonly int Capacity;
        internal readonly float Cost, Interval, Reach, Refill;

        internal FestivalKit(string name, int capacity, float cost, float interval, float reach, float refill)
        {
            Name = name;
            Capacity = capacity;
            Cost = cost;
            Interval = interval;
            Reach = reach;
            Refill = refill;
        }

        internal static readonly FestivalKit[] All =
        {
            new("奶蛙拳", 0, 34f, .41f, 1.82f, 0f),
            new("青柚泡泡枪", 12, 27f, .36f, 38f, 1.05f),
            new("橙子彩喷枪", 6, 14f, .73f, 16f, 1.42f),
            new("蓝莓连发枪", 32, 10f, .112f, 26f, 1.6f)
        };
    }
}

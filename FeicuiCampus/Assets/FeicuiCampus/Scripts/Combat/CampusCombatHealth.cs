using UnityEngine;

namespace FeicuiCampus.Combat
{
    // Festival play is reversible. Conversations, schedules and quest actors always recover.
    [DisallowMultipleComponent]
    public sealed class CampusCombatHealth : MonoBehaviour
    {
        internal CampusCombatTeam Team { get; private set; }
        public float Maximum { get; private set; }
        public float Current { get; private set; }
        public bool IsDown => Current <= 0f;
        internal float LastHit { get; private set; }
        internal Vector3 HitDirection { get; private set; }
        internal Vector3 AimPoint => transform.position + Vector3.up * .97f;
        internal bool InImpact { get; set; }
        private float counterStart, nextCounter;
        private bool counterLanded;
        private float recoverAt, immuneUntil;
        internal float RecoveryRemaining => Mathf.Max(0f, recoverAt - Time.time);

        internal void Initialize(CampusCombatTeam team, float maximum)
        {
            Team = team;
            Maximum = maximum;
            ResetHealth();
        }

        internal void ResetHealth()
        {
            counterStart = -10f;
            Current = Maximum;
            LastHit = -100f;
            immuneUntil = 0f;
            HitDirection = Vector3.zero;
        }

        internal bool TakeHit(CampusCombatDamage hit)
        {
            if (hit.Source == Team || hit.Amount <= 0f || !isActiveAndEnabled || Time.timeScale <= 0f ||
                InImpact || IsDown || Time.time < immuneUntil) return false;
            HitDirection = hit.Direction;
            LastHit = Time.time;
            Current = Mathf.Max(0, Current - hit.Amount);
            if (IsDown) recoverAt = Time.time + (Team == CampusCombatTeam.Player ? 2.25f : 3.25f);
            if (Team == CampusCombatTeam.Civilian && !IsDown && Time.time >= nextCounter)
            {
                counterStart = Time.time + .43f;
                nextCounter = Time.time + 1.55f;
                counterLanded = false;
            }
            return true;
        }

        internal bool ReactToTag(CampusPlayer player, CampusFrogActor frog, float dt)
        {
            if (IsDown) return frog.React(dt, this, 0f);
            float t = Time.time - counterStart;
            if (t >= -.45f && t < .42f && player && player.ControlsEnabled && !player.IsMounted &&
                !player.IsSwimming && !player.CombatHealth.IsDown)
            {
                Vector3 toward = player.CombatHealth.AimPoint - AimPoint;
                Vector3 flat = Vector3.ProjectOnPlane(toward, Vector3.up);
                if (flat.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 590f * dt);
                if (t > 0 && toward.sqrMagnitude < 1.95f * 1.95f && Mathf.Abs(toward.y) < .95f)
                {
                    if (t >= .13f && !counterLanded && Vector3.Dot(transform.forward, flat.normalized) > .54f &&
                        Physics.Raycast(AimPoint, toward.normalized, out var hit, toward.magnitude, Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(player.transform))
                    {
                        counterLanded = player.CombatHealth.TakeHit(new CampusCombatDamage(Team, toward, 18f));
                    }
                    return frog.React(dt, this, Mathf.Sin(t * Mathf.PI / .42f));
                }
            }
            return Time.time - LastHit < .31f && frog.React(dt, this, 0f);
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || InImpact) return;
            if (IsDown)
            {
                if (Time.time < recoverAt) return;
                ResetHealth();
                immuneUntil = Time.time + 1.5f;
                return;
            }
            if (Current < Maximum && Time.time - LastHit > 4.5f)
                Current = Mathf.MoveTowards(Current, Maximum, Time.deltaTime * 12f);
        }
    }
}

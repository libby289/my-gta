using UnityEngine;
using UnityEngine.UI;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    public sealed partial class CampusHud
    {
        private RectTransform kitPanel, energyFill, supplyFill, crosshair, opponentPanel, opponentFill;
        private Text kitName, supplyText, energyText, opponentText;
        private readonly Image[] reticle = new Image[4];
        private int shownCount = -1, shownEnergy = -1, shownSlot = -1;
        private bool shownRefill, shownDown;
        private CampusCombatHealth lastOpponent;
        private bool opponentDown;

        private void BuildFestivalHud(RectTransform parent)
        {
            kitPanel = Card(parent, "FestivalKit", Vector2.zero, Margin, 28, 340, 86, Jade);
            kitName = Label(kitPanel, "Name", "", 19, 15, 5, 200, 31, Ivory, bold: true);
            supplyText = Label(kitPanel, "Supply", "", 17, 204, 5, 120, 31, Jade, TextAnchor.MiddleRight);
            supplyFill = Meter(kitPanel, 16, 37, 308, Amber);
            energyText = Label(kitPanel, "Energy", "", 16, 15, 45, 308, 26, Mist);
            energyFill = Meter(kitPanel, 16, 73, 308, Jade);
            crosshair = Place(parent, "Reticle", Center, 0, 0, 38, 38);
            for (int i = 0; i < reticle.Length; i++)
            {
                RectTransform tick = Paint(Place(crosshair, "Petal", Center, 0, 0, 2.5f, 6), Ivory);
                tick.localRotation = Quaternion.Euler(0, 0, i * 90f);
                var outline = tick.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(0, 16, 18, 205);
                outline.effectDistance = new Vector2(1, -1);
                reticle[i] = tick.GetComponent<Image>();
            }
            opponentPanel = Card(parent, "Tagged", Center, 0, 72, 224, 47, Amber);
            opponentText = Label(opponentPanel, "Actor", "", 15, 6, 4, 212, 26, Ivory, TextAnchor.MiddleCenter);
            opponentText.horizontalOverflow = HorizontalWrapMode.Overflow;
            opponentFill = Meter(opponentPanel, 12, 35, 200, Amber);
            opponentPanel.gameObject.SetActive(false);
        }

        private void UpdateFestivalHud(CampusPlayer player, bool walking)
        {
            var health = player.CombatHealth;
            var combat = player.Combat;
            if (!health || !combat) return;
            if (kitPanel.gameObject.activeSelf != walking) kitPanel.gameObject.SetActive(walking);
            bool aiming = walking && !health.IsDown &&
                (player.FirstPerson || combat.Slot != 0 || combat.IsAiming || combat.IsFiring);
            if (crosshair.gameObject.activeSelf != aiming) crosshair.gameObject.SetActive(aiming);
            var other = walking ? combat.Tagged : null;
            if (opponentPanel.gameObject.activeSelf != (other != null)) opponentPanel.gameObject.SetActive(other != null);
            if (!walking) return;
            if (aiming)
            {
                Color color = Color.Lerp(Ivory, Amber, combat.HitFlash);
                float radius = (combat.IsAiming ? 5 : 9) + combat.Pulse * 3f;
                for (int i = 0; i < reticle.Length; i++)
                {
                    var item = reticle[i];
                    item.color = color;
                    item.rectTransform.anchoredPosition = item.rectTransform.localRotation * Vector3.up * radius;
                }
            }
            if (other)
            {
                if (lastOpponent != other || opponentDown != other.IsDown)
                {
                    opponentDown = other.IsDown;
                    lastOpponent = other;
                    string name = other.name.Split('·')[0].Trim();
                    opponentText.text = opponentDown ? name + "   ·   休息中" : name;
                }
                SetMeter(opponentFill, other.Current / other.Maximum);
            }
            if (shownEnergy != Mathf.CeilToInt(health.Current) || shownDown != health.IsDown)
            {
                shownEnergy = Mathf.CeilToInt(health.Current);
                shownDown = health.IsDown;
                energyText.text = shownDown ? "休息一下，即将恢复" : $"体力    {shownEnergy} / {health.Maximum:0}";
                SetMeter(energyFill, health.Current / health.Maximum);
            }
            energyText.color = Color.Lerp(Mist, new Color32(255, 124, 114, 255), Mathf.Clamp01(1f - (Time.time - health.LastHit) * 2f));
            if (shownSlot != combat.Slot || shownCount != combat.Remaining || shownRefill != combat.Refilling)
            {
                shownSlot = combat.Slot;
                shownCount = combat.Remaining;
                shownRefill = combat.Refilling;
                kitName.text = combat.Kit.Name;
                supplyText.text = shownSlot == 0 ? "近身" : shownRefill ? "补充中" : $"{shownCount} / {combat.Kit.Capacity}";
                supplyFill.GetComponent<Image>().color = CampusBubbleToys.Fizz(shownSlot);
            }
            SetMeter(supplyFill, shownSlot == 0 ? 1f - combat.Punch : shownRefill ? combat.Refill :
                (float)shownCount / combat.Kit.Capacity);
        }
    }
}

using System;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>The grenades of a life on the screen, their page in the menu of the weapons, and a throw with one key.</summary>
internal sealed partial class Tour
{
    private void PlanGrenades(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(2.5, () => m_Slot = 0);
        Step(0.3, () => screenshot("carried"));
        Step(1, () => main.ShowWeaponMenu());
        Step(0.5, () => screenshot("menu"));
        Step(1, () => main.ShowWeaponClass("shop.grenades", WeaponClass.Grenade));
        // Two flashes instead of one, so the oldest wish goes.
        Step(1, () => main.Menu.Mark(2));
        Step(0.5, () => screenshot("page"));
        Step(0.5, () => main.Menu.Select(0));
        Step(0.5, () => main.Menu.Select(0));
        Step(0.45, () => m_Buttons = InputButtons.ThrowGrenade);
        Step(0.1, () => screenshot("quick-throw"));
        Step(1.5, () => m_Buttons = InputButtons.None);
        Step(0.3, () => screenshot("back"));
    }
}

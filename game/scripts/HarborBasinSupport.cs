using System;
using Godot;
using Greyhaven;

public partial class HarborGame
{
    private Button basinStrikeButton;
    private bool choosingStrike;

    private void MakeBasinSupport()
    {
        basinStrikeButton = AddButton(ui, "重型导弹打击", 16, 162, 245, 38, () =>
        {
            if (!CanControl || world.HeavySupport?.Stage != BasinHeavySupport.Phase.Ready) return;
            choosingStrike = !choosingStrike;
            placing = null;
            structureTool = StructureTool.None;
            CancelDrag();
            UpdateBasinSupport();
        }, 15);
    }

    private void UpdateBasinSupport()
    {
        var support = world.HeavySupport;
        basinStrikeButton.Visible = basinObjective.Visible && support is { Visible: true };
        if (!basinStrikeButton.Visible)
        {
            view.HeavyAim = null;
            return;
        }
        Position(basinStrikeButton, basinObjective.Position.X, basinObjective.Position.Y + 40, 245, 38);
        int seconds = support.Stage == BasinHeavySupport.Phase.InFlight
            ? Math.Max(1, (int)Math.Ceiling(BasinHeavySupport.FlightSeconds - support.Seconds)) : 0;
        WriteCopy(basinStrikeButton, support.Stage switch
        {
            BasinHeavySupport.Phase.Ready when choosingStrike => "选敌方营地　Esc 取消",
            BasinHeavySupport.Phase.Ready => "重型导弹打击　×1",
            BasinHeavySupport.Phase.InFlight => $"导弹来袭　{seconds}",
            _ => "重型导弹已使用"
        });
        basinStrikeButton.Disabled = support.Stage != BasinHeavySupport.Phase.Ready;
        SetLit(basinStrikeButton, support.Stage == BasinHeavySupport.Phase.Ready);
    }

    private void UpdateStrikePointer(Vector2 mouse)
    {
        view.HeavyAim = choosingStrike && CanControl && OverBattlefield(mouse) ? view.Ground(mouse) : null;
        view.HeavyAimValid = view.HeavyAim is { } point && world.HeavySupport.CanTarget(point);
    }

    private bool HandleStrikeInput(InputEvent input)
    {
        if (!choosingStrike) return false;
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } &&
            input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) return false;
        choosingStrike = false;
        view.HeavyAim = null;
        UpdateBasinSupport();
        view.QueueRedraw();
        return true;
    }

    private void ConfirmBasinStrike(Vector2 position)
    {
        if (!world.HeavySupport.TryFire(view.Ground(position), view.Zoom)) { Feedback("reject"); return; }
        Feedback("attack");
        choosingStrike = false;
        view.HeavyAim = null;
        view.Placement = null;
        CancelDrag();
        stepper.Reset();
        CenterSequence();
        UpdateInterface();
    }

}

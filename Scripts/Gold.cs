using Godot;

[GlobalClass]
public partial class Gold : PickupResource
{
    [Export]
    public int GoldAmount { get; set; } = 5;

    public override void Activate()
    {
        base.Activate();

        if (PlayerReference is Player player && GodotObject.IsInstanceValid(player))
        {
            player.GainGold(GoldAmount);
        }
    }
}
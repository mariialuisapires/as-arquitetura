using OmoriRelay.Server.Contracts;

namespace OmoriRelay.Server.Rooms;

public class PlayerState
{
    public required string ConnectionId { get; set; }
    public required FairyRole Role { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public bool FacingLeft { get; set; }
    public int Coins { get; set; }
    public bool AtGate { get; set; }
    public bool OnSwitch { get; set; }
}

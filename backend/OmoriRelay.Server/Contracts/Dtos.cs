namespace OmoriRelay.Server.Contracts;

public record PositionUpdateDto(float X, float Y, float VelX, float VelY, bool FacingLeft, bool IsGrounded);

public record PositionBroadcastDto(FairyRole Role, float X, float Y, float VelX, float VelY, bool FacingLeft, bool IsGrounded);

public record CoinCollectedDto(FairyRole Role, string CoinId, int NewTotal);

public record SwitchStateChangedDto(FairyRole Role, bool IsOnSwitch);

public record GateStatusDto(int PlayersPresent);

public record PhaseTransitionDto(int NewPhase);

public record PlayerLeftDto(FairyRole Role);

public record PlayerDiedDto(FairyRole Role, float X, float Y);

public record CreateRoomResult(string RoomCode, FairyRole Role);

public record JoinRoomResult(bool Success, FairyRole? Role, string? ErrorReason);

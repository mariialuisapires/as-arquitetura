namespace OmoriRelay.Server.Rooms;

public static class RoomCodeGenerator
{
    // Excludes visually ambiguous characters (0/O, 1/I/L).
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int Length = 4;

    public static string Generate() =>
        new(Enumerable.Range(0, Length).Select(_ => Alphabet[Random.Shared.Next(Alphabet.Length)]).ToArray());
}

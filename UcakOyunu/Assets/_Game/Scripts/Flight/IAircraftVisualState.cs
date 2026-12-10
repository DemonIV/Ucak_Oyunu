namespace UcakOyunu.Flight
{
    /// <summary>
    /// <see cref="AircraftVisuals"/>'ın ihtiyaç duyduğu uçuş durumu. Fizikle uçan oyuncu uçağı ve
    /// rotayı izleyen yarış rakipleri bunu uygular → aynı model prefabı ikisinde de canlı görünür.
    /// </summary>
    public interface IAircraftVisualState
    {
        IFlightInput Input { get; }
        bool IsCrashed { get; }
        bool IsBoosting { get; }
        /// <summary>Azami hıza göre 0..1.</summary>
        float Speed01 { get; }
    }
}

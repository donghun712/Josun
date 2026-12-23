namespace Joseon.Gameplay.Weapons
{
    public interface IWeaponRuntime
    {
        string TelemetryId { get; set; }
        void MultiplyDamage(float multiplier);
        void MultiplyCooldown(float multiplier);
        void MultiplyRange(float multiplier);
    }
}

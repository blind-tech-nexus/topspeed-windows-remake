using System;
using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Vehicles;

namespace TopSpeed.Data
{
    internal static class VehicleCatalogOrdering
    {
        // The vehicle list is shown fastest first so the menu order matches how
        // the cars actually perform. The returned values are the original
        // catalog indices, because selection stores the index.
        public static IReadOnlyList<int> IndicesFastestFirst()
        {
            var indices = new int[VehicleCatalog.VehicleCount];
            for (var i = 0; i < indices.Length; i++)
                indices[i] = i;

            Array.Sort(indices, (left, right) =>
            {
                var bySpeed = VehicleCatalog.Vehicles[right].TopSpeed.CompareTo(VehicleCatalog.Vehicles[left].TopSpeed);
                if (bySpeed != 0)
                    return bySpeed;
                return string.Compare(
                    VehicleCatalog.Vehicles[left].Name,
                    VehicleCatalog.Vehicles[right].Name,
                    StringComparison.OrdinalIgnoreCase);
            });
            return indices;
        }

        public static string BuildDisplayName(int vehicleIndex)
        {
            var vehicle = VehicleCatalog.Vehicles[vehicleIndex];
            var requirement = ResolveGearRequirementText(vehicle);
            var speed = LocalizationService.Format(
                LocalizationService.Mark("maximum speed {0} kilometers per hour"),
                (int)Math.Round(vehicle.TopSpeed));
            return string.IsNullOrEmpty(requirement)
                ? LocalizationService.Format(
                    LocalizationService.Mark("{0}, {1}"),
                    vehicle.Name,
                    speed)
                : LocalizationService.Format(
                    LocalizationService.Mark("{0}, {1}, {2}"),
                    vehicle.Name,
                    requirement,
                    speed);
        }

        // A car that only accepts one kind of gearbox says so in the list, so a
        // player never starts a race with an unusable transmission.
        private static string ResolveGearRequirementText(VehicleParameters vehicle)
        {
            var supported = vehicle.SupportedTransmissionTypes;
            var supportsAutomatic = TransmissionSelect.SupportsAutomatic(supported);
            var supportsManual = TransmissionSelect.SupportsManual(supported);
            if (supportsAutomatic && !supportsManual)
                return LocalizationService.Mark("Needs automatic gear apply");
            if (supportsManual && !supportsAutomatic)
                return LocalizationService.Mark("Needs manual gear apply");
            return string.Empty;
        }
    }
}

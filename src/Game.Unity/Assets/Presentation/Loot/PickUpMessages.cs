using Game.Core.Loot;

namespace Game.Presentation
{
    /// <summary>The HUD message for a pick-up result; null for results that show nothing.</summary>
    public static class PickUpMessages
    {
        public static string Text(PickUpResult result, string baseId)
        {
            switch (result)
            {
                case PickUpResult.PickedUp:
                    return string.IsNullOrEmpty(baseId) ? "Picked up" : "Picked up " + baseId;
                case PickUpResult.TooFar:
                    return "Too far";
                case PickUpResult.InventoryFull:
                    return "Inventory full";
                case PickUpResult.Gone:
                    return "Already taken";
                default:
                    return null; // Dead and NotAGroundItem: the server doesn't answer those
            }
        }
    }
}

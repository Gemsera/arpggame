using System.Collections.Generic;
using System.Text;
using Game.Core.Characters;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Presentation
{
    /// <summary>The HUD text for a refused inventory move. Moved and NoChange show nothing.</summary>
    public static class InventoryMessages
    {
        /// <summary>
        /// The message for an outcome, or null for Moved and NoChange. Every other outcome has a text (a test checks each
        /// MoveOutcome, so a new one without a text fails). Unmet requirements read "Requires 30 strength (you have 20)".
        /// </summary>
        public static string Text(MoveOutcome outcome, IReadOnlyList<UnmetRequirement> unmet = null)
        {
            switch (outcome)
            {
                case MoveOutcome.Moved:
                case MoveOutcome.NoChange:
                    return null;
                case MoveOutcome.NotFound: return "That item isn't there any more";
                case MoveOutcome.BadTarget: return "Can't put it there";
                case MoveOutcome.SlotDoesNotAccept: return "That slot doesn't take this item";
                case MoveOutcome.Blocked: return "Another item blocks that slot"; // blocks are data-driven, not only hands
                case MoveOutcome.RequirementsNotMet: return Requirements(unmet);
                case MoveOutcome.NoRoom: return "No room in the backpack";
                case MoveOutcome.CellsOccupied: return "Something is in the way";
                case MoveOutcome.Dead: return "Can't move items while dead";
                default: return null;
            }
        }

        private static string Requirements(IReadOnlyList<UnmetRequirement> unmet)
        {
            if (unmet == null || unmet.Count == 0)
                return "Requirements not met";
            var sb = new StringBuilder("Requires ");
            for (int i = 0; i < unmet.Count; i++)
            {
                if (i > 0)
                    sb.Append(", ");
                UnmetRequirement u = unmet[i];
                string actual = StatText.Number(u.Actual);
                if (u.Kind == RequirementKind.Level)
                    sb.Append("level ").Append(u.Required).Append(" (you are ").Append(actual).Append(')');
                else
                    sb.Append(u.Required).Append(' ').Append(u.Kind.ToString().ToLowerInvariant())
                      .Append(" (you have ").Append(actual).Append(')');
            }
            return sb.ToString();
        }
    }
}

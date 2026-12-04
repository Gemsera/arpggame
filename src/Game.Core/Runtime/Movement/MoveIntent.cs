namespace Game.Core.Movement
{
    /// <summary>What a <see cref="MoveIntent"/> asks for. Stored as a byte so it's cheap to send as input.</summary>
    public enum MoveIntentKind : byte
    {
        /// <summary>Stand still.</summary>
        None = 0,

        /// <summary>Move along a world-space ground direction (WASD, a stick). Its length (0 to 1) scales the speed.</summary>
        Direction = 1,

        /// <summary>Move toward a world-space ground point and stop there (click-to-move).</summary>
        Target = 2,
    }

    /// <summary>
    /// What a player wants to do with their movement this tick: never raw keys. Prediction and the server only ever
    /// see the intent, and both turn it into movement with <see cref="GroundMotion.Step"/>. The intent comes from
    /// the client, so it isn't trusted: <see cref="GroundMotion.Step"/> cleans it up (non-finite values stop, longer
    /// directions are clamped to length 1). Blittable.
    /// </summary>
    public readonly struct MoveIntent
    {
        public readonly MoveIntentKind Kind;

        /// <summary>A direction for <see cref="MoveIntentKind.Direction"/>, a point for <see cref="MoveIntentKind.Target"/>; unused for None.</summary>
        public readonly GroundVector Value;

        public MoveIntent(MoveIntentKind kind, GroundVector value)
        {
            Kind = kind;
            Value = value;
        }

        public static MoveIntent None => default;

        public static MoveIntent Toward(GroundVector direction) => new MoveIntent(MoveIntentKind.Direction, direction);

        public static MoveIntent To(GroundVector point) => new MoveIntent(MoveIntentKind.Target, point);

        public override string ToString() => Kind == MoveIntentKind.None ? "None" : Kind + " " + Value;
    }
}

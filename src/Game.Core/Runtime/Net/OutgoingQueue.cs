using System;
using System.Collections.Generic;

namespace Game.Core.Net
{
    /// <summary>
    /// One connection's queue of encoded messages, sent a byte budget at a time so a large burst (a full inventory send)
    /// spreads over several ticks instead of filling the reliable channel at once. Messages always leave in the order
    /// they were queued.
    /// </summary>
    /// <remarks>
    /// Netcode retries reliable RPCs that hit the reliable window (32 packets in Netcode 6.6.0) on later ticks, so this
    /// isn't needed for delivery; it keeps the burst from crowding out other reliable traffic and keeps the backlog
    /// visible and bounded on our side. A single message larger than the budget still goes out, alone, so nothing can
    /// get stuck.
    /// </remarks>
    public sealed class OutgoingQueue
    {
        private readonly Queue<byte[]> _messages = new Queue<byte[]>();

        /// <summary>Messages waiting.</summary>
        public int Count => _messages.Count;

        /// <summary>Bytes waiting, over all messages.</summary>
        public int QueuedBytes { get; private set; }

        /// <summary>Queues one encoded message (1 byte or more). The queue keeps the array; don't change it afterwards.</summary>
        public void Enqueue(byte[] payload)
        {
            if (payload == null)
                throw new ArgumentNullException(nameof(payload));
            if (payload.Length == 0)
                throw new ArgumentException("A message has at least one byte.", nameof(payload));
            _messages.Enqueue(payload);
            QueuedBytes += payload.Length;
        }

        /// <summary>
        /// Sends messages from the front while the bytes sent by this call stay within <paramref name="budgetBytes"/>.
        /// The first message always goes, even if it alone is over the budget. Returns the bytes sent.
        /// </summary>
        public int Drain(int budgetBytes, Action<byte[]> send)
        {
            if (budgetBytes < 1)
                throw new ArgumentOutOfRangeException(nameof(budgetBytes), budgetBytes, "The budget must be 1 byte or more.");
            if (send == null)
                throw new ArgumentNullException(nameof(send));

            int sent = 0;
            while (_messages.Count > 0)
            {
                byte[] next = _messages.Peek();
                if (sent > 0 && sent + next.Length > budgetBytes)
                    break;
                _messages.Dequeue();
                QueuedBytes -= next.Length;
                sent += next.Length;
                send(next);
            }
            return sent;
        }

        /// <summary>Drops every waiting message (the connection is gone).</summary>
        public void Clear()
        {
            _messages.Clear();
            QueuedBytes = 0;
        }
    }
}

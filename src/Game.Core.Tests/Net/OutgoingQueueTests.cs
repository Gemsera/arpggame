using System;
using System.Collections.Generic;
using Game.Core.Net;
using NUnit.Framework;

namespace Game.Core.Tests.Net
{
    /// <summary>OutgoingQueue: order kept across ticks, the byte budget respected, an oversized message still sent alone.</summary>
    public class OutgoingQueueTests
    {
        private static byte[] Message(byte id, int size)
        {
            var bytes = new byte[size];
            bytes[0] = id;
            return bytes;
        }

        private static List<byte> DrainIds(OutgoingQueue queue, int budget, out int sent)
        {
            var ids = new List<byte>();
            sent = queue.Drain(budget, m => ids.Add(m[0]));
            return ids;
        }

        [Test]
        public void Drain_KeepsOrder_AcrossTicks_AndRespectsTheBudget()
        {
            var queue = new OutgoingQueue();
            for (byte i = 1; i <= 10; i++)
                queue.Enqueue(Message(i, 300));
            Assert.That(queue.QueuedBytes, Is.EqualTo(3000));

            Assert.That(DrainIds(queue, 1000, out int sent1), Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(sent1, Is.EqualTo(900), "a fourth 300-byte message would pass 1000");
            Assert.That(DrainIds(queue, 1000, out _), Is.EqualTo(new byte[] { 4, 5, 6 }));
            Assert.That(DrainIds(queue, 1000, out _), Is.EqualTo(new byte[] { 7, 8, 9 }));
            Assert.That(DrainIds(queue, 1000, out int sent4), Is.EqualTo(new byte[] { 10 }));
            Assert.That(sent4, Is.EqualTo(300));
            Assert.That(queue.Count, Is.Zero);
            Assert.That(queue.QueuedBytes, Is.Zero);
        }

        [Test]
        public void Drain_FillsTheBudgetExactly()
        {
            var queue = new OutgoingQueue();
            queue.Enqueue(Message(1, 600));
            queue.Enqueue(Message(2, 400));
            queue.Enqueue(Message(3, 1));

            Assert.That(DrainIds(queue, 1000, out int sent), Is.EqualTo(new byte[] { 1, 2 }));
            Assert.That(sent, Is.EqualTo(1000));
        }

        [Test]
        public void AMessageBiggerThanTheBudget_StillGoesOut_Alone()
        {
            var queue = new OutgoingQueue();
            queue.Enqueue(Message(1, 900));
            queue.Enqueue(Message(2, 10));

            Assert.That(DrainIds(queue, 500, out int sent), Is.EqualTo(new byte[] { 1 }));
            Assert.That(sent, Is.EqualTo(900));
            Assert.That(DrainIds(queue, 500, out _), Is.EqualTo(new byte[] { 2 }));
        }

        [Test]
        public void MessagesQueuedBetweenDrains_GoBehindTheBacklog()
        {
            var queue = new OutgoingQueue();
            queue.Enqueue(Message(1, 600));
            queue.Enqueue(Message(2, 600));
            Assert.That(DrainIds(queue, 1000, out _), Is.EqualTo(new byte[] { 1 }));

            queue.Enqueue(Message(3, 10)); // e.g. a move result, queued behind its delta

            Assert.That(DrainIds(queue, 1000, out _), Is.EqualTo(new byte[] { 2, 3 }));
        }

        [Test]
        public void AnEmptyQueue_SendsNothing()
        {
            var queue = new OutgoingQueue();
            Assert.That(DrainIds(queue, 1000, out int sent), Is.Empty);
            Assert.That(sent, Is.Zero);
        }

        [Test]
        public void Clear_DropsEverything()
        {
            var queue = new OutgoingQueue();
            queue.Enqueue(Message(1, 5));
            queue.Enqueue(Message(2, 5));

            queue.Clear();

            Assert.That(queue.Count, Is.Zero);
            Assert.That(queue.QueuedBytes, Is.Zero);
            Assert.That(DrainIds(queue, 1000, out _), Is.Empty);
        }

        [Test]
        public void BadArguments_Throw()
        {
            var queue = new OutgoingQueue();
            Assert.Throws<ArgumentNullException>(() => queue.Enqueue(null!));
            Assert.Throws<ArgumentException>(() => queue.Enqueue(Array.Empty<byte>()));
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.Drain(0, _ => { }));
            Assert.Throws<ArgumentNullException>(() => queue.Drain(100, null!));
        }
    }
}

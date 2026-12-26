using System;

namespace Fomoxa.Relay.Transports
{
    internal sealed class PartWindow
    {
        public const int PartsInFlight = 16;
        public static readonly TimeSpan ResendInterval = TimeSpan.FromMilliseconds(300);

        private readonly bool[] isDone;
        private readonly TimeSpan?[] askedAt;
        private int left;

        public PartWindow(int count)
        {
            isDone = new bool[count];
            askedAt = new TimeSpan?[count];
            left = count;
        }

        public int Count => isDone.Length;

        public bool IsWhole => left == 0;

        public void Done(int index)
        {
            if (index < isDone.Length && !isDone[index])
            {
                isDone[index] = true;
                left--;
            }
        }

        public void AskForDue(TimeSpan now, Action<int> ask)
        {
            int inFlight = 0;
            for (int index = 0; index < isDone.Length && inFlight < PartsInFlight; index++)
            {
                if (isDone[index])
                {
                    continue;
                }

                inFlight++;
                if (askedAt[index] == null || now - askedAt[index] >= ResendInterval)
                {
                    askedAt[index] = now;
                    ask(index);
                }
            }
        }
    }
}

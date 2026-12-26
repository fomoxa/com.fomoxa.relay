using System;
using System.Collections.Generic;

namespace Fomoxa.Relay
{
    public enum PlayerDataErrorCode
    {
        Unknown = 0,
        Changed = 1,
        PlayerFull = 2,
        StorageFull = 3,
        PlayerNotFound = 4,
        InvalidRequest = 5,
        KeyRefused = 6,
        NotOffered = 7,
        RateLimited = 8,
        Unavailable = 9,
        Unreachable = 10,
        Undecryptable = 11,
        AccountUnpaid = 12,
        WrongFormat = 13,
        SharedFull = 14,
    }

    public sealed class PlayerDataException : Exception
    {
        internal PlayerDataException(PlayerDataErrorCode code, string message, TimeSpan? retryAfter = null, IReadOnlyList<int>? changed = null, Exception? cause = null, bool isNoItem = false)
            : base(message, cause)
        {
            Code = code;
            RetryAfter = retryAfter;
            ChangedWrites = changed ?? Array.Empty<int>();
            IsNoItem = isNoItem;
        }

        public PlayerDataErrorCode Code { get; }

        public TimeSpan? RetryAfter { get; }

        public IReadOnlyList<int> ChangedWrites { get; }

        internal bool IsNoItem { get; }

        internal bool MayPass => Code is PlayerDataErrorCode.RateLimited or PlayerDataErrorCode.Unavailable or PlayerDataErrorCode.Unreachable;
    }
}

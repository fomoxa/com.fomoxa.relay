using System;

namespace Fomoxa.Relay
{
    public enum RelayErrorCode : ushort
    {
        Unknown = 0,
        InvalidApp = 1,
        InvalidToken = 2,
        QuotaExceeded = 3,
        AppLocked = 4,
        RegionFull = 5,
        Banned = 6,
        RoomNotFound = 7,
        RoomFull = 8,
        RoomClosed = 9,
        RateLimited = 10,
        UnsupportedSdk = 11,
        HostQuotaExceeded = 12,
        ServiceUnavailable = 13,
        InvalidRequest = 14,
        NoMatchFound = 15,
        TicketNotFound = 16,
        Kicked = 17,
        SignedOut = 18,
        IdentityTaken = 19,
        LoginRefused = 20,
        LoginRequired = 21,
        HostChanging = 22,
        PartyNotFound = 23,
        PartyFull = 24,
        PartySearchStopped = 25,
        PartyTooLarge = 26,
        Unreachable = 1000,
        TlsRejected = 1001,
        Incompatible = 1002,
        Disconnected = 1003,
    }

    public sealed class RelayError
    {
        public RelayError(RelayErrorCode code, string? detail = null, TimeSpan? retryAfter = null, DateTimeOffset? until = null)
        {
            Code = code;
            Detail = detail ?? "";
            Message = Detail.Length > 0 && IsToldByEdge(code) ? Detail : DefaultMessage(code);
            RetryAfter = retryAfter;
            Until = until;
        }

        public RelayErrorCode Code { get; }

        public string Message { get; }

        public string Detail { get; }

        public TimeSpan? RetryAfter { get; }

        public DateTimeOffset? Until { get; }

        public override string ToString() =>
            Detail.Length == 0 || Detail == Message ? $"{Code}: {Message}" : $"{Code}: {Message} ({Detail})";

        public static string DefaultMessage(RelayErrorCode code) => code switch
        {
            RelayErrorCode.InvalidApp => "the AppId is not a Fomoxa Relay app",
            RelayErrorCode.InvalidToken => "this player may not open rooms",
            RelayErrorCode.QuotaExceeded => "the app has reached the player limit of its plan",
            RelayErrorCode.AppLocked => "the app is locked; see the Fomoxa dashboard",
            RelayErrorCode.RegionFull => "the region has no room for another session; try again later",
            RelayErrorCode.Banned => "this player is banned",
            RelayErrorCode.RoomNotFound => "no open room was found",
            RelayErrorCode.RoomFull => "the room is full",
            RelayErrorCode.RoomClosed => "the room no longer accepts players",
            RelayErrorCode.RateLimited => "too many requests; try again later",
            RelayErrorCode.UnsupportedSdk => "this version of com.fomoxa.relay is no longer supported; update the package",
            RelayErrorCode.HostQuotaExceeded => "this player may not open another room right now",
            RelayErrorCode.ServiceUnavailable => "the Fomoxa Relay cloud is briefly unavailable; try again later",
            RelayErrorCode.InvalidRequest => "the request to the Fomoxa Relay cloud is not valid",
            RelayErrorCode.NoMatchFound => "no match was found in time",
            RelayErrorCode.TicketNotFound => "the place in the match queue was lost",
            RelayErrorCode.Kicked => "this player was removed from the room",
            RelayErrorCode.SignedOut => "this player is not signed in any more",
            RelayErrorCode.IdentityTaken => "this account belongs to another player of the game",
            RelayErrorCode.LoginRefused => "the login provider did not confirm this player",
            RelayErrorCode.LoginRequired => "this game is played only with a linked account",
            RelayErrorCode.HostChanging => "the room is moving to another host; try again in a moment",
            RelayErrorCode.PartyNotFound => "the party is gone, or this player is not in it any more",
            RelayErrorCode.PartyFull => "the party is full",
            RelayErrorCode.PartySearchStopped => "the party stopped looking for a match",
            RelayErrorCode.PartyTooLarge => "the party has more players than a match of this queue",
            RelayErrorCode.Unreachable => "the Fomoxa Relay cloud cannot be reached",
            RelayErrorCode.TlsRejected => "the certificate of the Fomoxa Relay cloud was not trusted",
            RelayErrorCode.Incompatible => "the Fomoxa Relay cloud speaks another protocol version",
            RelayErrorCode.Disconnected => "the connection to the Fomoxa Relay cloud ended",
            _ => "the Fomoxa Relay cloud returned an unexpected error",
        };

        private static bool IsToldByEdge(RelayErrorCode code) => code is RelayErrorCode.Banned or RelayErrorCode.InvalidRequest;
    }

    public sealed class RelayException : Exception
    {
        public RelayException(RelayError error) : base(error.ToString())
        {
            Error = error;
        }

        public RelayError Error { get; }
    }
}

using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal static class RelayErrors
    {
        public static RelayError OfNode(ushort code) => EdgeClient.FromFailure(new RelayFailure { Code = code });

        public static RelayError Of(Task refused) =>
            refused.Exception?.InnerException is RelayException relay
                ? relay.Error
                : new RelayError(RelayErrorCode.Unknown, refused.Exception?.InnerException?.Message);
    }
}

using System;
using Fomoxa.Networking.Transports;

namespace Fomoxa.Relay.Transports
{
    internal sealed class NodeDoors
    {
        private readonly IConnectionTransportFactory? udp;
        private readonly IConnectionTransportFactory webSocket;
        private readonly Action udpBlocked;

        public NodeDoors(IConnectionTransportFactory? udp, IConnectionTransportFactory webSocket, Action udpBlocked)
        {
            this.udp = udp;
            this.webSocket = webSocket;
            this.udpBlocked = udpBlocked;
        }

        public bool UdpBlocked { get; private set; }

        public bool UdpWorks => udp != null && !UdpBlocked;

        public void StayOnWebSocket()
        {
            if (udp != null)
            {
                UdpBlocked = true;
                udpBlocked();
            }
        }

        public ITransportConnector OpenUdp(NodeAddress node) => udp!.CreateConnector(node.Address, node.Port, node.Grant);

        public ITransportConnector OpenWebSocket(NodeAddress node) => webSocket.CreateConnector(node.WebSocketUrl, node.Port, node.Grant);
    }

    internal readonly struct NodeAddress
    {
        public NodeAddress(string address, ushort port, string webSocketUrl, ReadOnlyMemory<byte> grant)
        {
            Address = address;
            Port = port;
            WebSocketUrl = webSocketUrl;
            Grant = grant;
        }

        public string Address { get; }

        public ushort Port { get; }

        public string WebSocketUrl { get; }

        public ReadOnlyMemory<byte> Grant { get; }
    }
}

using System;
using System.Collections.Generic;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Wire;

namespace Fomoxa.Relay.Transports
{
    internal sealed class NodeDoors : IDisposable
    {
        private static readonly TimeSpan GoodbyePatience = TimeSpan.FromSeconds(2);

        private readonly IConnectionTransportFactory? udp;
        private readonly IConnectionTransportFactory webSocket;
        private readonly Action udpBlocked;
        private readonly List<(ITransport Transport, TimeSpan GivesUpAt)> leaving = new List<(ITransport Transport, TimeSpan GivesUpAt)>();
        private readonly byte[] ignored = new byte[RelayWire.HeaderSize + RelayWire.FrameBudget];
        private bool disposed;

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

        public void SeeOut(ITransport transport, TimeSpan now)
        {
            transport.CloseGracefully();
            if (disposed)
            {
                transport.Dispose();
                return;
            }

            leaving.Add((transport, now + GoodbyePatience));
        }

        public void Tick(TimeSpan now)
        {
            for (int index = leaving.Count - 1; index >= 0; index--)
            {
                (ITransport transport, TimeSpan givesUpAt) = leaving[index];
                if (now >= givesUpAt || HasClosed(transport))
                {
                    leaving.RemoveAt(index);
                    transport.Dispose();
                }
            }
        }

        public void Dispose()
        {
            disposed = true;
            leaving.ForEach(left => left.Transport.Dispose());
            leaving.Clear();
        }

        private bool HasClosed(ITransport transport)
        {
            TransportSignal signal;
            do
            {
                signal = transport.Receive(ignored).Signal;
            }
            while (signal == TransportSignal.Ok);

            return signal != TransportSignal.WouldBlock;
        }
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

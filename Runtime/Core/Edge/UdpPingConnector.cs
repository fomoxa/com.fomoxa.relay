using System;
using System.Net;
using System.Net.Sockets;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Transports;

namespace Fomoxa.Relay.Edge
{
    internal sealed class UdpPingConnector : ITransportConnector
    {
        private readonly HostResolver resolver;
        private readonly ushort port;

        public UdpPingConnector(string host, ushort port)
        {
            resolver = new HostResolver(host);
            this.port = port;
        }

        public ConnectStatus Poll(out ITransport transport)
        {
            transport = null!;
            switch (resolver.Poll(out IPAddress[] addresses))
            {
                case ResolveStatus.Pending:
                    return ConnectStatus.Pending;
                case ResolveStatus.Failed:
                    return ConnectStatus.Failed;
            }

            foreach (IPAddress address in addresses)
            {
                Socket? socket = Open(new IPEndPoint(address, port));
                if (socket != null)
                {
                    transport = new Datagrams(socket);
                    return ConnectStatus.Connected;
                }
            }

            return ConnectStatus.Failed;
        }

        public void Dispose()
        {
        }

        private static Socket? Open(IPEndPoint remote)
        {
            Socket? socket = null;
            try
            {
                socket = new Socket(remote.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                socket.Connect(remote);
                return socket;
            }
            catch (SocketException)
            {
                socket?.Dispose();
                return null;
            }
        }

        private sealed class Datagrams : ITransport
        {
            private readonly Socket socket;

            public Datagrams(Socket socket)
            {
                this.socket = socket;
            }

            public TransportKind Kind => TransportKind.Message;

            public SendOutcome Send(ReadOnlySpan<byte> bytes)
            {
                socket.Send(bytes, SocketFlags.None, out SocketError error);
                return error == SocketError.Success ? SendOutcome.Ok : SendOutcome.Error;
            }

            public ReceiveOutcome Receive(Span<byte> buffer)
            {
                int length = socket.Receive(buffer, SocketFlags.None, out SocketError error);
                return error switch
                {
                    SocketError.Success or SocketError.MessageSize => ReceiveOutcome.Ok(length),
                    SocketError.WouldBlock => ReceiveOutcome.WouldBlock,
                    _ => ReceiveOutcome.Closed,
                };
            }

            public void CloseGracefully()
            {
            }

            public void Dispose() => socket.Dispose();
        }
    }
}

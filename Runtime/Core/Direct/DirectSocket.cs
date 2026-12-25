using System;
using System.Net;
using System.Net.Sockets;

namespace Fomoxa.Relay.Direct
{
    internal interface IDirectSocket : IDisposable
    {
        IPEndPoint Local { get; }

        IPEndPoint Node { get; }

        bool Send(byte[] datagram, int length, IPEndPoint to);

        bool TryReceive(byte[] datagram, out int length, out IPEndPoint from);
    }

    internal sealed class DirectSocket : IDirectSocket
    {
        private const int SioUdpConnectionReset = -1744830452;

        private readonly Socket socket;
        private readonly EndPoint anyone;

        private DirectSocket(Socket socket, IPEndPoint local, IPEndPoint node)
        {
            this.socket = socket;
            Local = local;
            Node = node;
            anyone = new IPEndPoint(Any(node.AddressFamily), 0);
        }

        public IPEndPoint Local { get; }

        public IPEndPoint Node { get; }

        public static IDirectSocket? Open(IPAddress[] addresses, ushort port)
        {
            foreach (IPAddress address in addresses)
            {
                IDirectSocket? opened = Open(new IPEndPoint(address, port));
                if (opened != null)
                {
                    return opened;
                }
            }

            return null;
        }

        public bool Send(byte[] datagram, int length, IPEndPoint to)
        {
            try
            {
                return socket.SendTo(datagram, 0, length, SocketFlags.None, to) == length;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        public bool TryReceive(byte[] datagram, out int length, out IPEndPoint from)
        {
            while (true)
            {
                EndPoint sender = anyone;
                try
                {
                    length = socket.ReceiveFrom(datagram, 0, datagram.Length, SocketFlags.None, ref sender);
                    from = (IPEndPoint)sender;
                    return true;
                }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.ConnectionReset || error.SocketErrorCode == SocketError.MessageSize)
                {
                }
                catch (SocketException)
                {
                    length = 0;
                    from = Node;
                    return false;
                }
            }
        }

        public void Dispose() => socket.Dispose();

        private static IDirectSocket? Open(IPEndPoint node)
        {
            Socket? opened = null;
            try
            {
                using var route = new Socket(node.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
                route.Connect(node);
                opened = new Socket(node.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                IgnoreConnectionReset(opened);
                opened.Bind(new IPEndPoint(Any(node.AddressFamily), 0));
                var local = new IPEndPoint(((IPEndPoint)route.LocalEndPoint!).Address, ((IPEndPoint)opened.LocalEndPoint!).Port);
                return new DirectSocket(opened, local, node);
            }
            catch (SocketException)
            {
                opened?.Dispose();
                return null;
            }
        }

        private static IPAddress Any(AddressFamily family) => family == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;

        private static void IgnoreConnectionReset(Socket socket)
        {
            try
            {
                socket.IOControl(SioUdpConnectionReset, new byte[] { 0, 0, 0, 0 }, null);
            }
            catch (Exception error) when (error is SocketException || error is PlatformNotSupportedException)
            {
            }
        }
    }
}

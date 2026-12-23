using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Mirror.Discovery;
using NUnit.Framework;
using UnityEngine;

namespace Mirror.Tests.NetworkDiscoveryTests
{
    // the listen loops run via Task.Run here, so that a loop which never yields
    // fails the test instead of freezing the Editor.
    public class NetworkDiscoveryTests
    {
        const int TimeoutMs = 2000;

        static readonly FieldInfo serverUdpClientField = typeof(NetworkDiscoveryBase<ServerRequest, ServerResponse>)
            .GetField("serverUdpClient", BindingFlags.Instance | BindingFlags.NonPublic);

        GameObject go;
        NetworkDiscovery discovery;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject();
            discovery = go.AddComponent<NetworkDiscovery>();
            discovery.secretHandshake = 42;
        }

        [TearDown]
        public void TearDown()
        {
            discovery.StopDiscovery();

            // a closed socket ends any loop that a failed test left running
            UdpClient closed = new UdpClient(0);
            closed.Close();
            SetServerSocket(closed);

            Object.DestroyImmediate(go);
        }

        void SetServerSocket(UdpClient socket) => serverUdpClientField.SetValue(discovery, socket);

        // https://github.com/MirrorNetworking/Mirror/issues/4134
        // Shutdown() sets the socket to null while the loop may still be running.
        [Test]
        public void ServerListenAsync_EndsWithoutSocket()
        {
            Task listen = Task.Run(() => discovery.ServerListenAsync());
            Assert.That(listen.Wait(TimeoutMs), Is.True);
        }

        [Test]
        public void ServerListenAsync_EndsAfterStopDiscovery()
        {
            SetServerSocket(new UdpClient(0));
            Task listen = Task.Run(() => discovery.ServerListenAsync());

            // wait until it's receiving
            Thread.Sleep(100);
            Assert.That(listen.IsCompleted, Is.False);

            discovery.StopDiscovery();
            Assert.That(listen.Wait(TimeoutMs), Is.True);
        }

        // restarting discovery starts a new loop.
        // the previous one should not continue on the new socket.
        [Test]
        public void ServerListenAsync_EndsAfterSocketWasReplaced()
        {
            using (UdpClient first = new UdpClient(0))
            using (UdpClient second = new UdpClient(0))
            using (UdpClient sender = new UdpClient())
            {
                SetServerSocket(first);
                Task listen = Task.Run(() => discovery.ServerListenAsync());

                // wait until it's receiving
                Thread.Sleep(100);
                SetServerSocket(second);

                // wake up the loop with an invalid handshake
                int port = ((IPEndPoint)first.Client.LocalEndPoint).Port;
                sender.Send(new byte[8], 8, new IPEndPoint(IPAddress.Loopback, port));

                Assert.That(listen.Wait(TimeoutMs), Is.True);
            }
        }
    }
}

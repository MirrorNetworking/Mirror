using System.Collections;
using System.Net;
using System.Net.Sockets;
using kcp2k;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Mirror.Tests.Runtime
{
    public class ThreadedKcpTransportTests
    {
        GameObject go;
        ThreadedKcpTransport transport;

        [SetUp]
        public void SetUp()
        {
            // configure before Awake() starts the worker thread
            go = new GameObject();
            go.SetActive(false);
            transport = go.AddComponent<ThreadedKcpTransport>();
            transport.DualMode = false;
            transport.Port = FindFreePort();
            go.SetActive(true);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        static ushort FindFreePort()
        {
            using (UdpClient socket = new UdpClient(0))
                return (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
        }

        static bool IsPortFree(ushort port)
        {
            try
            {
                using (new UdpClient(port)) return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        // https://github.com/MirrorNetworking/Mirror/issues/4135
        // OnApplicationQuit order is undefined. if the transport shuts down before
        // NetworkManager stops the server, then ServerStop is never processed
        // because the worker thread has already ended.
        [UnityTest]
        public IEnumerator Shutdown_BeforeServerStop_FreesPort()
        {
            transport.ServerStart();

            // the worker thread binds the port
            float timeout = Time.realtimeSinceStartup + 5;
            while (IsPortFree(transport.Port) && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(IsPortFree(transport.Port), Is.False);

            transport.Shutdown();
            transport.ServerStop();
            Assert.That(IsPortFree(transport.Port), Is.True);
        }
    }
}

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;

namespace WindowsClient.Infrastructure.Networking
{
    public sealed class UdpNodeStatusClient : INodeStatusClient
    {
        private static readonly byte[] StatusRequestPayload = Encoding.ASCII.GetBytes("r\n");
        private readonly TimeSpan timeout;
        private readonly TimeSpan idleTimeout;

        public UdpNodeStatusClient()
            : this(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(120))
        {
        }

        public UdpNodeStatusClient(TimeSpan timeout)
            : this(timeout, TimeSpan.FromMilliseconds(120))
        {
        }

        public UdpNodeStatusClient(TimeSpan timeout, TimeSpan idleTimeout)
        {
            this.timeout = timeout;
            this.idleTimeout = idleTimeout;
        }

        public NodeStatusResult Query(int managementPort)
        {
            if (managementPort < 1 || managementPort > 65535)
            {
                return NodeStatusResult.Failure(string.Format("管理端口无效：{0}", managementPort));
            }

            try
            {
                using (var client = new UdpClient())
                {
                    client.Connect("localhost", managementPort);
                    client.Client.ReceiveTimeout = (int)timeout.TotalMilliseconds;

                    client.Send(StatusRequestPayload, StatusRequestPayload.Length);

                    IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);
                    byte[] buffer;
                    try
                    {
                        buffer = client.Receive(ref remoteEP);
                    }
                    catch (SocketException ex)
                    {
                        if (ex.SocketErrorCode == SocketError.TimedOut)
                        {
                            return NodeStatusResult.Failure(string.Format("查询 localhost:{0} 超时。", managementPort));
                        }
                        return NodeStatusResult.Failure(string.Format("查询 localhost:{0} 失败：{1}", managementPort, ex.Message));
                    }

                    StringBuilder responseText = new StringBuilder();
                    responseText.Append(Encoding.UTF8.GetString(buffer));

                    client.Client.ReceiveTimeout = (int)idleTimeout.TotalMilliseconds;
                    while (true)
                    {
                        try
                        {
                            buffer = client.Receive(ref remoteEP);
                            responseText.Append(Encoding.UTF8.GetString(buffer));
                        }
                        catch (SocketException ex)
                        {
                            if (ex.SocketErrorCode == SocketError.TimedOut)
                            {
                                break;
                            }
                            return NodeStatusResult.Failure(string.Format("查询 localhost:{0} 失败：{1}", managementPort, ex.Message));
                        }
                    }

                    return NodeStatusResult.Success(responseText.ToString());
                }
            }
            catch (ObjectDisposedException ex)
            {
                return NodeStatusResult.Failure(string.Format("查询 localhost:{0} 失败：{1}", managementPort, ex.Message));
            }
            catch (Exception ex)
            {
                return NodeStatusResult.Failure(string.Format("查询 localhost:{0} 发生错误：{1}", managementPort, ex.Message));
            }
        }
    }
}

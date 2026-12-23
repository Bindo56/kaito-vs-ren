using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ConceptHaus.Fighting.Net.Ugs
{
    /// <summary>
    /// The connection between the two players: Unity Transport through Relay. The session calls
    /// <see cref="StartAsync(NetworkConfiguration, CancellationToken)"/> with the Relay data on both machines
    /// and <see cref="StopAsync"/> when it ends; the fight only sees an <see cref="IOnlineLink"/>.
    /// </summary>
    public sealed class RelayLink : INetworkHandler, IOnlineLink
    {
        const float StartTimeoutSeconds = 15f;
        const int DisconnectTimeoutMs = 10000;
        const int MaxPacket = 512;
        const int MaxQueued = 256;

        NetworkDriver _driver;
        NetworkPipeline _fast, _safe;
        NetworkConnection _peer;
        readonly Queue<(byte[] data, int length)> _inbox = new Queue<(byte[], int)>();
        readonly Stack<byte[]> _pool = new Stack<byte[]>();

        /// <summary>True while this machine accepts the other player's connection.</summary>
        public bool IsHosting => _driver.IsCreated && _driver.Listening;
        public bool IsConnected => _driver.IsCreated && _peer.IsCreated &&
                                   _driver.GetConnectionState(_peer) == NetworkConnection.State.Connected;

        // ------------------------------------------------------------------ session side

        public Task StartAsync(NetworkConfiguration configuration) => StartAsync(configuration, CancellationToken.None);

        public async Task StartAsync(NetworkConfiguration configuration, CancellationToken cancellationToken)
        {
            Close();
            // RelayClientData is only filled in when Unity Netcode is installed; each side's own data is here.
            RelayServerData relay = configuration.RelayServerData;
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref relay);
            settings.WithNetworkConfigParameters(disconnectTimeoutMS: DisconnectTimeoutMs);
            _driver = NetworkDriver.Create(settings);
            _fast = _driver.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
            _safe = _driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            try
            {
                if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new InvalidOperationException("Could not open a network port.");
                await PumpUntil(() => _driver.Bound, cancellationToken);
                if (configuration.Role == NetworkRole.Client)
                {
                    _peer = _driver.Connect(relay.Endpoint);
                    await PumpUntil(() => IsConnected, cancellationToken);
                }
                else if (_driver.Listen() != 0)
                {
                    throw new InvalidOperationException("Could not listen for the other player.");
                }
            }
            catch
            {
                Close();
                throw;
            }
        }

        async Task PumpUntil(Func<bool> done, CancellationToken cancellationToken)
        {
            float deadline = Time.realtimeSinceStartup + StartTimeoutSeconds;
            while (true)
            {
                Pump();
                cancellationToken.ThrowIfCancellationRequested();
                if (!_driver.IsCreated) throw new OperationCanceledException("The connection was closed while starting.");
                if (done()) return;
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Timed out connecting through Relay.");
                await Task.Yield();
            }
        }

        public Task StopAsync()
        {
            Close();
            return Task.CompletedTask;
        }

        void Close()
        {
            if (_driver.IsCreated)
            {
                if (_peer.IsCreated)
                {
                    _driver.Disconnect(_peer);
                    _driver.ScheduleUpdate().Complete(); // sends the goodbye
                }
                _driver.Dispose();
            }
            _driver = default;
            _peer = default;
            while (_inbox.Count > 0) _pool.Push(_inbox.Dequeue().data);
        }

        // ------------------------------------------------------------------ fight side

        public void Pump()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            if (_driver.Listening)
            {
                NetworkConnection incoming;
                while ((incoming = _driver.Accept()) != default)
                {
                    // Rooms hold two players, so a second connection is the same seat joining again.
                    if (_peer.IsCreated) _driver.Disconnect(_peer);
                    _peer = incoming;
                }
            }

            NetworkEvent.Type type;
            while ((type = _driver.PopEvent(out var connection, out var reader)) != NetworkEvent.Type.Empty)
            {
                if (connection != _peer) continue;
                if (type == NetworkEvent.Type.Disconnect) _peer = default;
                else if (type == NetworkEvent.Type.Data && reader.Length <= MaxPacket)
                {
                    if (_inbox.Count >= MaxQueued) _pool.Push(_inbox.Dequeue().data);
                    byte[] data = _pool.Count > 0 ? _pool.Pop() : new byte[MaxPacket];
                    int length = reader.Length;
                    for (int i = 0; i < length; i++) data[i] = reader.ReadByte();
                    _inbox.Enqueue((data, length));
                }
            }
        }

        public void Send(ReadOnlySpan<byte> packet, bool reliable)
        {
            if (!IsConnected || _driver.BeginSend(reliable ? _safe : _fast, _peer, out var writer) != 0) return;
            foreach (byte b in packet) writer.WriteByte(b);
            _driver.EndSend(writer);
        }

        public bool TryReceive(Span<byte> buffer, out int length)
        {
            length = 0;
            if (_inbox.Count == 0) return false;
            var (data, size) = _inbox.Dequeue();
            _pool.Push(data);
            data.AsSpan(0, size).CopyTo(buffer);
            length = size;
            return true;
        }
    }
}

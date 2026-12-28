using System;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// Peer-to-peer rollback (GGPO style, NETWORKING.md section 5). Each tick: read packets; if a remote
    /// input arrived that differs from what was predicted, load the state of that frame and re-simulate to
    /// the present; then, unless too far ahead, enter the local input <see cref="RollbackSettings.InputDelay"/>
    /// frames ahead, predict the remote input by repeating the last one, save, step and send.
    /// Both peers run the same code; confirmed frames are hashed and compared to catch desyncs.
    /// Allocation-free after construction.
    /// </summary>
    public sealed class RollbackSession
    {
        const int InputRing = 128;
        const int HashRing = 8;

        readonly IPeerLink _link;
        readonly ISimRunner _sim;
        RollbackSettings _settings;
        readonly int _side;

        readonly InputFrame[] _local = new InputFrame[InputRing];
        readonly InputFrame[] _remote = new InputFrame[InputRing];
        readonly InputFrame[] _used = new InputFrame[InputRing];

        readonly int[] _myHashFrame = new int[HashRing];
        readonly uint[] _myHash = new uint[HashRing];
        readonly int[] _theirHashFrame = new int[HashRing];
        readonly uint[] _theirHash = new uint[HashRing];
        readonly int[] _stepHashFrame = new int[HashRing];
        readonly uint[] _stepHash = new uint[HashRing];

        readonly float[] _localAdvantage;
        readonly float[] _remoteAdvantage;

        readonly byte[] _sendBuffer = new byte[InputPacket.MaxSize];
        readonly byte[] _receiveBuffer = new byte[512];
        InputPacket _out = new InputPacket { Inputs = new InputFrame[InputPacket.MaxInputs] };
        InputPacket _in = new InputPacket { Inputs = new InputFrame[InputPacket.MaxInputs] };

        int _frame;
        int _localNewest;
        int _remoteNewest = -1;
        int _remoteAck = -1;
        int _remoteFrame = -1;
        int _firstMismatch = int.MaxValue;
        int _nextHashFrame;
        int _advantageSamples;
        sbyte _lastRemoteAdvantage;
        int _lastLocalAdvantage;
        int _waitCooldown;
        ushort _tick;
        ushort _lastRemoteStamp;
        int _roundTripTicks16 = -1; // smoothed round trip in ticks, 4 fractional bits
        NetStats _stats;

        /// <summary>Frames simulated so far; the next frame to step.</summary>
        public int Frame => _frame;
        /// <summary>The frame the next local input passed to <see cref="Advance"/> will apply to.</summary>
        public int NextLocalFrame => _localNewest + 1;
        public int LocalSide => _side;
        public RollbackSettings Settings => _settings;
        /// <summary>True while replaying frames after a misprediction: effects should not be re-triggered.</summary>
        public bool IsResimulating { get; private set; }
        /// <summary>The first frame the last rollback ran again.</summary>
        public int RolledBackTo { get; private set; }
        public NetStats Stats => _stats;
        /// <summary>The other machine has already stepped its first frame.</summary>
        public bool RemoteStarted => _remoteFrame > 0;
        /// <summary>Everything up to and including this frame is final: no rollback can change it any more.</summary>
        public int FinalFrame => Math.Min(_frame - 1, _remoteNewest);

        /// <param name="localSide">1 if this machine plays P1, 2 for P2.</param>
        public RollbackSession(IPeerLink link, int localSide, RollbackSettings settings, ISimRunner sim)
        {
            if (localSide != 1 && localSide != 2) throw new ArgumentOutOfRangeException(nameof(localSide));
            if (settings.MaxPrediction < 1 || settings.MaxPrediction > 32) throw new ArgumentOutOfRangeException(nameof(settings), "MaxPrediction must be 1 to 32");
            if (settings.InputDelay < 0 || settings.InputDelay > 10) throw new ArgumentOutOfRangeException(nameof(settings), "InputDelay must be 0 to 10");
            if (settings.HashInterval < 1) settings.HashInterval = 16;
            if (settings.TimeSyncWindow < 1) settings.TimeSyncWindow = 32;
            _link = link;
            _sim = sim;
            _settings = settings;
            _side = localSide;
            _localAdvantage = new float[settings.TimeSyncWindow];
            _remoteAdvantage = new float[settings.TimeSyncWindow];

            // The first InputDelay frames have no local input yet: they are neutral on both machines.
            _localNewest = settings.InputDelay - 1;
            _nextHashFrame = settings.HashInterval;
            for (int i = 0; i < HashRing; i++) _myHashFrame[i] = _theirHashFrame[i] = _stepHashFrame[i] = -1;
            _stats.FirstDesyncFrame = -1;
        }

        /// <summary>
        /// One tick in which the fight has not begun here yet, as during the entrance: measures the round trip and
        /// hears whether the other side has begun. Sends no inputs, so the input delay is still free to change.
        /// </summary>
        public void Idle()
        {
            if (_frame > 0) throw new InvalidOperationException("The fight has begun.");
            _tick++;
            _stats.TicksSinceReceive++;
            Receive();
            _stats.RoundTripMs = RoundTripTicks * 1000 / Simulation.TicksPerSecond;
            Send(0, 0);
        }

        /// <summary>
        /// Picks the input delay from the round trip measured while idle. Only this machine's inputs are delayed by it, so
        /// the two sides need not agree. Keeps the delay it was made with if nothing was measured.
        /// </summary>
        public void FitInputDelay()
        {
            if (_frame > 0) throw new InvalidOperationException("The fight has begun.");
            if (_roundTripTicks16 < 0) return;
            _settings.InputDelay = RollbackSettings.AutoInputDelay(_stats.RoundTripMs);
            _localNewest = _settings.InputDelay - 1;
        }

        /// <summary>
        /// Runs one tick with this machine's input. Returns the frames stepped forward: 1, or 0 when the
        /// session waited (for remote inputs, or for time sync). A re-simulation, if any, happens inside.
        /// </summary>
        public int Advance(InputFrame localInput)
        {
            _tick++;
            _stats.TicksSinceReceive++;
            Receive();

            if (_firstMismatch < _frame) Rollback(_firstMismatch);
            _firstMismatch = int.MaxValue;

            ConfirmHashes();
            UpdateTimeSync();

            int predicted = _frame - _remoteNewest; // remote frames this step would have to guess
            if (predicted > _settings.MaxPrediction)
            {
                _stats.Stalls++;
                SendInputs();
                return 0;
            }
            if (ShouldWait())
            {
                _stats.Waits++;
                SendInputs();
                return 0;
            }

            _localNewest++;
            _local[_localNewest % InputRing] = localInput;
            StepFrame();
            SendInputs();
            return 1;
        }

        void Rollback(int from)
        {
            int depth = _frame - from;
            RolledBackTo = from;
            _stats.Rollbacks++;
            _stats.RolledBackFrames += depth;
            _stats.LastRollback = depth;
            if (depth > _stats.MaxRollback) _stats.MaxRollback = depth;

            IsResimulating = true;
            _sim.Load(from);
            int end = _frame;
            _frame = from;
            while (_frame < end) StepFrame();
            IsResimulating = false;
        }

        void StepFrame()
        {
            int f = _frame;
            var remote = RemoteInput(f);
            _used[f % InputRing] = remote;
            var local = _local[f % InputRing];

            _sim.Save(f);
            if (_side == 1) _sim.Step(local, remote);
            else _sim.Step(remote, local);
            _frame = f + 1;

            if (_frame % _settings.HashInterval == 0)
            {
                int slot = (_frame / _settings.HashInterval) % HashRing;
                _stepHashFrame[slot] = _frame;
                _stepHash[slot] = _sim.Hash();
            }
        }

        InputFrame RemoteInput(int frame)
        {
            if (frame <= _remoteNewest) return _remote[frame % InputRing];
            return _remoteNewest >= 0 ? _remote[_remoteNewest % InputRing] : InputFrame.Neutral;
        }

        // ------------------------------------------------------------------ receive

        void Receive()
        {
            while (_link.TryReceive(_receiveBuffer, out int length))
            {
                if (length < 1) continue;
                var data = new ReadOnlySpan<byte>(_receiveBuffer, 0, length);
                switch ((MessageType)data[0])
                {
                    case MessageType.Input:
                        if (_in.Read(data)) OnInput(ref _in);
                        break;
                    case MessageType.Hash:
                        var hash = new HashPacket();
                        if (hash.Read(data)) OnRemoteHash(hash.Frame, hash.Hash);
                        break;
                }
            }
        }

        void OnInput(ref InputPacket p)
        {
            _stats.TicksSinceReceive = 0;
            for (int i = 0; i < p.Count; i++)
            {
                int f = p.FirstFrame + i;
                if (f != _remoteNewest + 1) continue; // already held, or a gap (an older packet was lost)
                var input = p.Inputs[i];
                _remote[f % InputRing] = input;
                _remoteNewest = f;
                if (f < _frame && !_used[f % InputRing].Equals(input) && f < _firstMismatch)
                    _firstMismatch = f;
            }
            if (p.Ack > _remoteAck) _remoteAck = p.Ack;

            // Stamps and frames only move forward; an old packet arriving late says nothing new.
            if ((short)(p.Stamp - _lastRemoteStamp) > 0 || _remoteFrame < 0)
            {
                _lastRemoteStamp = p.Stamp;
                if (p.SenderFrame > _remoteFrame) _remoteFrame = p.SenderFrame;
                _lastRemoteAdvantage = p.Advantage;
                if (p.Echo != 0)
                {
                    int rtt16 = (ushort)(_tick - p.Echo) << 4;
                    _roundTripTicks16 = _roundTripTicks16 < 0 ? rtt16 : (_roundTripTicks16 * 7 + rtt16) / 8;
                }
            }
        }

        // ------------------------------------------------------------------ send

        void SendInputs()
        {
            int from = _remoteAck + 1;
            int count = _localNewest - from + 1;
            if (count < 0) count = 0;
            Send(from, Math.Min(count, InputPacket.MaxInputs));
        }

        void Send(int from, int count)
        {
            _out.SenderFrame = _frame;
            _out.FirstFrame = from;
            _out.Count = count;
            _out.Ack = _remoteNewest;
            // The same sample time sync averaged this tick, so both sides compare like with like.
            _out.Advantage = (sbyte)Math.Max(-127, Math.Min(127, _lastLocalAdvantage));
            _out.Stamp = _tick;
            _out.Echo = _lastRemoteStamp;
            for (int i = 0; i < count; i++) _out.Inputs[i] = _local[(from + i) % InputRing];
            int length = _out.Write(_sendBuffer);
            _link.Send(new ReadOnlySpan<byte>(_sendBuffer, 0, length), false);
        }

        // ------------------------------------------------------------------ time sync

        int RoundTripTicks => _roundTripTicks16 < 0 ? 0 : (_roundTripTicks16 + 8) >> 4;

        /// <summary>Own frame minus the estimated remote frame (its last reported frame plus half a round trip).</summary>
        int LocalAdvantage()
        {
            if (_remoteFrame < 0) return 0;
            return _frame - (_remoteFrame + RoundTripTicks / 2);
        }

        void UpdateTimeSync()
        {
            int slot = _advantageSamples % _localAdvantage.Length;
            _lastLocalAdvantage = LocalAdvantage();
            _localAdvantage[slot] = _lastLocalAdvantage;
            _remoteAdvantage[slot] = _lastRemoteAdvantage;
            _advantageSamples++;
            if (_waitCooldown > 0) _waitCooldown--;

            _stats.Frame = _frame;
            _stats.RemoteFrame = _remoteFrame;
            _stats.ConfirmedFrame = _remoteNewest;
            _stats.RoundTripMs = RoundTripTicks * 1000 / Simulation.TicksPerSecond;
            _stats.FrameAdvantage = AverageAdvantage();
        }

        /// <summary>How many frames this side runs ahead of the other, halved so both sides meet in the middle.</summary>
        float AverageAdvantage()
        {
            int n = Math.Min(_advantageSamples, _localAdvantage.Length);
            if (n == 0) return 0;
            float local = 0, remote = 0;
            for (int i = 0; i < n; i++)
            {
                local += _localAdvantage[i];
                remote += _remoteAdvantage[i];
            }
            return (local - remote) / (2f * n);
        }

        bool ShouldWait()
        {
            if (_remoteFrame < 0 || _advantageSamples < _localAdvantage.Length || _waitCooldown > 0) return false;
            if (_stats.FrameAdvantage < 1f) return false;
            _waitCooldown = _settings.TimeSyncCooldown;
            return true;
        }

        // ------------------------------------------------------------------ desync detection

        /// <summary>Hashes every HashInterval-th state once all inputs before it are known on both sides.</summary>
        void ConfirmHashes()
        {
            int confirmedUpTo = Math.Min(_frame, _remoteNewest + 1);
            while (_nextHashFrame <= confirmedUpTo)
            {
                int f = _nextHashFrame;
                int slot = (f / _settings.HashInterval) % HashRing;
                if (_stepHashFrame[slot] == f)
                {
                    _myHashFrame[slot] = f;
                    _myHash[slot] = _stepHash[slot];
                    var packet = new HashPacket { Frame = f, Hash = _stepHash[slot] };
                    Span<byte> buffer = stackalloc byte[HashPacket.Size];
                    packet.Write(buffer);
                    _link.Send(buffer, false);
                    Compare(slot);
                }
                _nextHashFrame += _settings.HashInterval;
            }
        }

        void OnRemoteHash(int frame, uint hash)
        {
            if (frame <= 0 || frame % _settings.HashInterval != 0) return;
            int slot = (frame / _settings.HashInterval) % HashRing;
            _theirHashFrame[slot] = frame;
            _theirHash[slot] = hash;
            Compare(slot);
        }

        void Compare(int slot)
        {
            if (_myHashFrame[slot] < 0 || _myHashFrame[slot] != _theirHashFrame[slot]) return;
            _stats.HashesCompared++;
            if (_myHash[slot] != _theirHash[slot])
            {
                _stats.Desyncs++;
                if (_stats.FirstDesyncFrame < 0) _stats.FirstDesyncFrame = _myHashFrame[slot];
            }
            _theirHashFrame[slot] = -1; // compared once
        }
    }
}

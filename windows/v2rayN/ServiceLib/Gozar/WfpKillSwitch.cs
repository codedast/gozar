using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace ServiceLib.Gozar;

/// <summary>
/// Kill switch on the Windows Filtering Platform (the layer Windows Firewall itself is built on), the
/// way Mullvad / WireGuard do it. Windows Firewall's "default block" is not enough: Windows ships many
/// outbound ALLOW rules (DNS client, Edge WebView, system services) that win over the default policy,
/// and the leak test found DNS and HTTPS escaping with the real IP when the tunnel died.
///
/// gozar adds its own persistent sublayer with, on the ALE connect / receive-accept layers (v4 + v6):
///   permit  gozar.exe, xray.exe, sing-box.exe (they must reach the server and the subscription)
///   permit  traffic on the TUN adapter (everything the tunnel carries)
///   permit  loopback, LAN / link-local / multicast, DHCP
///   block   everything else
/// A block in any sublayer beats a permit elsewhere, so Windows' own allow rules cannot bypass it.
/// Filters are PERSISTENT: they survive a crash of gozar and a reboot until gozar removes them.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WfpKillSwitch
{
    // gozar's sublayer; filter keys are derived from it so they can be removed without enumeration.
    public static readonly Guid SubLayerKey = new("6e7a4c1b-3d9f-4b8e-9a61-5c2f0b7d0001");
    private const int MaxFilters = 128;
    // Within the sublayer the highest-weight matching filter decides:
    // gozar programs, the tunnel and loopback > no DNS to the LAN > LAN / DHCP > block everything.
    private const byte WeightTrusted = 15, WeightNoLanDns = 12;

    private static readonly Guid LayerConnectV4 = new("c38d57d1-05a7-4c33-904f-7fbceee60e82");
    private static readonly Guid LayerConnectV6 = new("4a72393b-319f-44bc-84c3-ba54dcb3b6b4");
    private static readonly Guid LayerAcceptV4 = new("e1cd9fe7-f4b5-4273-96c0-592e487b8650");
    private static readonly Guid LayerAcceptV6 = new("a3b42c97-9f04-4672-b87e-cee9c483257f");
    private static readonly Guid CondAppId = new("d78e1e87-8644-4ea5-9437-d809ecefc971");
    private static readonly Guid CondLocalInterface = new("4cd62a49-59c3-4969-b7f3-bda5d32890a4");
    private static readonly Guid CondRemoteAddress = new("b235ae9a-1d64-49b8-a44c-5ff3d9095045");
    private static readonly Guid CondFlags = new("632ce23b-5167-435c-86d7-e903684aa80c");
    private static readonly Guid CondRemotePort = new("c35a604d-d22b-4e1a-91b4-68f674ee674b");
    private static readonly Guid CondLocalPort = new("0c1ba1af-5765-453f-af22-a8f791ac775b");
    private static readonly Guid CondProtocol = new("3971ef2b-623e-4f9a-8cb1-6e79b806b9a7");

    private const uint ActionBlock = 0x1001, ActionPermit = 0x1002;
    private const uint FilterFlagPersistent = 0x1, SubLayerFlagPersistent = 0x1;
    private const uint MatchEqual = 0, MatchFlagsAnySet = 7;
    private const uint TypeUInt8 = 1, TypeUInt16 = 2, TypeUInt32 = 3, TypeUInt64 = 4, TypeByteBlob = 12, TypeV4Mask = 0x100, TypeV6Mask = 0x101;
    private const uint ConditionFlagIsLoopback = 0x1;
    private const uint RpcCAuthnWinNt = 10;
    private const uint ErrAlreadyExists = 0x80320009, ErrNotFound = 0x80320008, ErrSubLayerNotFound = 0x80320007, ErrFilterNotFound = 0x80320003;

    /// <summary>Puts the block in place (replacing any previous gozar filters) in one transaction.</summary>
    /// <param name="programs">Executables allowed to reach the internet directly.</param>
    /// <param name="tunInterfaceAlias">The TUN adapter whose traffic is allowed (null: none yet).</param>
    public static void Engage(IEnumerable<string> programs, string? tunInterfaceAlias)
    {
        using var engine = Engine.Open();
        engine.Begin();
        try
        {
            RemoveAll(engine);
            AddSubLayer(engine);
            var builder = new FilterBuilder(engine);
            var tunLuid = tunInterfaceAlias is null ? (ulong?)null : GetInterfaceLuid(tunInterfaceAlias);
            foreach (var (layer, v6) in new[] { (LayerConnectV4, false), (LayerAcceptV4, false), (LayerConnectV6, true), (LayerAcceptV6, true) })
            {
                foreach (var p in programs.Distinct(StringComparer.OrdinalIgnoreCase).Where(File.Exists))
                {
                    builder.AppId(layer, p);
                }
                if (tunLuid is { } luid)
                {
                    builder.Permit(layer, WeightTrusted, Cond.UInt64(CondLocalInterface, luid));
                }
                builder.Permit(layer, WeightTrusted, Cond.Flags(CondFlags, ConditionFlagIsLoopback));
                // DNS to the local network (the router / ISP resolver) would leak every looked-up name:
                // it is blocked above the LAN permits; gozar's own cores still resolve (WeightTrusted).
                builder.Block(layer, WeightNoLanDns, Cond.UInt8(CondProtocol, 17), Cond.UInt16(CondRemotePort, 53));
                builder.Block(layer, WeightNoLanDns, Cond.UInt8(CondProtocol, 6), Cond.UInt16(CondRemotePort, 53));
                if (v6)
                {
                    foreach (var (addr, prefix) in new[] { ("fe80::", 10), ("ff00::", 8), ("fc00::", 7) })
                    {
                        builder.Permit(layer, 10, Cond.V6(CondRemoteAddress, IPAddress.Parse(addr), (byte)prefix));
                    }
                    builder.Permit(layer, 10, Cond.UInt8(CondProtocol, 17), Cond.UInt16(CondLocalPort, 546), Cond.UInt16(CondRemotePort, 547));
                }
                else
                {
                    foreach (var (addr, mask) in new[] { ("10.0.0.0", "255.0.0.0"), ("172.16.0.0", "255.240.0.0"), ("192.168.0.0", "255.255.0.0"),
                                 ("169.254.0.0", "255.255.0.0"), ("224.0.0.0", "240.0.0.0"), ("255.255.255.255", "255.255.255.255") })
                    {
                        builder.Permit(layer, 10, Cond.V4(CondRemoteAddress, IPAddress.Parse(addr), IPAddress.Parse(mask)));
                    }
                    builder.Permit(layer, 10, Cond.UInt8(CondProtocol, 17), Cond.UInt16(CondLocalPort, 68), Cond.UInt16(CondRemotePort, 67));
                }
                builder.Block(layer);
            }
            engine.Commit();
        }
        catch
        {
            engine.Abort();
            throw;
        }
        ResetUntrustedTcp(programs, tunInterfaceAlias);
    }

    /// <summary>
    /// WFP judges a connection when it is made, so TCP connections that were already open before the
    /// block (e.g. opened while the tunnel was down) would keep flowing outside it. Resets every
    /// non-local IPv4 TCP connection that is not gozar's own and not on the tunnel.
    /// </summary>
    private static void ResetUntrustedTcp(IEnumerable<string> programs, string? tunAlias)
    {
        try
        {
            var trusted = new HashSet<int>();
            var names = programs.Select(p => Path.GetFileNameWithoutExtension(p)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var proc in System.Diagnostics.Process.GetProcesses())
            {
                if (names.Contains(proc.ProcessName))
                {
                    trusted.Add(proc.Id);
                }
                proc.Dispose();
            }
            var tunAddrs = tunAlias is null ? new HashSet<uint>() : NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.Name.Equals(tunAlias, StringComparison.OrdinalIgnoreCase))
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                .Select(a => BitConverter.ToUInt32(a.Address.GetAddressBytes(), 0)).ToHashSet();

            var size = 0;
            Native.GetExtendedTcpTable(IntPtr.Zero, ref size, false, 2, 5, 0);
            var buf = Marshal.AllocHGlobal(size);
            try
            {
                if (Native.GetExtendedTcpTable(buf, ref size, false, 2, 5, 0) != 0)
                {
                    return;
                }
                var count = Marshal.ReadInt32(buf);
                for (var i = 0; i < count; i++)
                {
                    // MIB_TCPROW_OWNER_PID: state, localAddr, localPort, remoteAddr, remotePort, pid (6 x DWORD)
                    var row = buf + 4 + (i * 24);
                    var state = Marshal.ReadInt32(row);
                    var local = unchecked((uint)Marshal.ReadInt32(row, 4));
                    var remote = unchecked((uint)Marshal.ReadInt32(row, 12));
                    var pid = Marshal.ReadInt32(row, 20);
                    if (state != 5 || trusted.Contains(pid) || tunAddrs.Contains(local) || IsLocalV4(remote))
                    {
                        continue;   // only ESTABLISHED, untrusted, off-tunnel, to the internet
                    }
                    var entry = new int[5];
                    for (var k = 0; k < 5; k++)
                    {
                        entry[k] = Marshal.ReadInt32(row, k * 4);
                    }
                    entry[0] = 12;  // MIB_TCP_STATE_DELETE_TCB
                    _ = Native.SetTcpEntry(entry);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch
        {
            // best effort: new connections are blocked regardless
        }
    }

    private static bool IsLocalV4(uint networkOrder)
    {
        var b = BitConverter.GetBytes(networkOrder);
        return b[0] is 10 or 127 || (b[0] == 172 && (b[1] & 0xF0) == 16) || (b[0] == 192 && b[1] == 168)
               || (b[0] == 169 && b[1] == 254) || b[0] >= 224 || networkOrder == 0;
    }

    /// <summary>Removes every gozar filter and the sublayer. Safe to call when nothing is installed.</summary>
    public static void Release()
    {
        using var engine = Engine.Open();
        engine.Begin();
        try
        {
            RemoveAll(engine);
            engine.Commit();
        }
        catch
        {
            engine.Abort();
            throw;
        }
    }

    /// <summary>True when gozar's sublayer exists (the block is, or was left, in place).</summary>
    public static bool IsInstalled()
    {
        using var engine = Engine.Open();
        var key = SubLayerKey;
        var rc = Native.FwpmSubLayerGetByKey0(engine.Handle, ref key, out var sub);
        if (rc == 0)
        {
            Native.FwpmFreeMemory0(ref sub);
            return true;
        }
        return false;
    }

    private static void RemoveAll(Engine engine)
    {
        for (var i = 0; i < MaxFilters; i++)
        {
            var key = FilterKey(i);
            var rc = Native.FwpmFilterDeleteByKey0(engine.Handle, ref key);
            if (rc != 0 && rc != ErrNotFound && rc != ErrFilterNotFound)
            {
                throw new Win32ExceptionWithCode("FwpmFilterDeleteByKey0", rc);
            }
        }
        var sub = SubLayerKey;
        var rs = Native.FwpmSubLayerDeleteByKey0(engine.Handle, ref sub);
        if (rs != 0 && rs != ErrSubLayerNotFound && rs != ErrNotFound)
        {
            throw new Win32ExceptionWithCode("FwpmSubLayerDeleteByKey0", rs);
        }
    }

    private static void AddSubLayer(Engine engine)
    {
        var name = Marshal.StringToHGlobalUni("gozar kill switch");
        var desc = Marshal.StringToHGlobalUni("Blocks all traffic outside the gozar tunnel");
        try
        {
            var s = new FWPM_SUBLAYER0
            {
                subLayerKey = SubLayerKey,
                displayName = name,
                displayDescription = desc,
                flags = SubLayerFlagPersistent,
                weight = 0xFFFF,
            };
            var rc = Native.FwpmSubLayerAdd0(engine.Handle, ref s, IntPtr.Zero);
            if (rc != 0 && rc != ErrAlreadyExists)
            {
                throw new Win32ExceptionWithCode("FwpmSubLayerAdd0", rc);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(name);
            Marshal.FreeHGlobal(desc);
        }
    }

    /// <summary>Deterministic filter keys: the sublayer key with the last two bytes replaced by the index.</summary>
    internal static Guid FilterKey(int index)
    {
        var b = SubLayerKey.ToByteArray();
        b[14] = (byte)(0x80 | (index >> 8));
        b[15] = (byte)(index & 0xFF);
        return new Guid(b);
    }

    private static ulong GetInterfaceLuid(string alias)
    {
        // By alias: NetworkInterface.GetIPv4/6Properties throws on an adapter without that protocol
        // (the sing-box TUN has IPv4 only), so the index route is not reliable.
        var rc = Native.ConvertInterfaceAliasToLuid(alias, out var luid);
        if (rc != 0)
        {
            throw new Win32ExceptionWithCode("ConvertInterfaceAliasToLuid", (uint)rc);
        }
        return luid;
    }

    // ---------- filter construction ----------

    private sealed class FilterBuilder(Engine engine)
    {
        private int _next;

        public void Permit(Guid layer, byte weight, params Cond[] conditions) => Add(layer, ActionPermit, weight, conditions);

        public void Block(Guid layer) => Add(layer, ActionBlock, 0, []);

        public void Block(Guid layer, byte weight, params Cond[] conditions) => Add(layer, ActionBlock, weight, conditions);

        public void AppId(Guid layer, string path)
        {
            var rc = Native.FwpmGetAppIdFromFileName0(path, out var blobPtr);
            if (rc != 0)
            {
                throw new Win32ExceptionWithCode("FwpmGetAppIdFromFileName0", rc);
            }
            try
            {
                Add(layer, ActionPermit, WeightTrusted, [Cond.Blob(CondAppId, blobPtr)]);
            }
            finally
            {
                Native.FwpmFreeMemory0(ref blobPtr);
            }
        }

        private void Add(Guid layer, uint action, byte weight, Cond[] conditions)
        {
            if (_next >= MaxFilters)
            {
                throw new InvalidOperationException("too many kill switch filters");
            }
            var allocations = new List<IntPtr>();
            try
            {
                var condSize = Marshal.SizeOf<FWPM_FILTER_CONDITION0>();
                var condArray = conditions.Length == 0 ? IntPtr.Zero : Marshal.AllocHGlobal(condSize * conditions.Length);
                if (condArray != IntPtr.Zero)
                {
                    allocations.Add(condArray);
                }
                for (var i = 0; i < conditions.Length; i++)
                {
                    Marshal.StructureToPtr(conditions[i].ToNative(allocations), condArray + i * condSize, false);
                }
                var name = Marshal.StringToHGlobalUni("gozar kill switch");
                allocations.Add(name);
                var f = new FWPM_FILTER0
                {
                    filterKey = FilterKey(_next),
                    displayName = name,
                    flags = FilterFlagPersistent,
                    layerKey = layer,
                    subLayerKey = SubLayerKey,
                    weightType = TypeUInt8,
                    weightValue = weight,
                    numFilterConditions = (uint)conditions.Length,
                    filterCondition = condArray,
                    actionType = action,
                };
                var rc = Native.FwpmFilterAdd0(engine.Handle, ref f, IntPtr.Zero, out _);
                if (rc != 0)
                {
                    throw new Win32ExceptionWithCode("FwpmFilterAdd0", rc);
                }
                _next++;
            }
            finally
            {
                foreach (var a in allocations)
                {
                    Marshal.FreeHGlobal(a);
                }
            }
        }
    }

    /// <summary>A filter condition in managed form; converted to native memory when the filter is added.</summary>
    private sealed record Cond(Guid Field, uint Match, uint Type, ulong Scalar, byte[]? Bytes, IntPtr Pointer)
    {
        public static Cond UInt8(Guid f, byte v) => new(f, MatchEqual, TypeUInt8, v, null, IntPtr.Zero);
        public static Cond UInt16(Guid f, ushort v) => new(f, MatchEqual, TypeUInt16, v, null, IntPtr.Zero);
        public static Cond Flags(Guid f, uint v) => new(f, MatchFlagsAnySet, TypeUInt32, v, null, IntPtr.Zero);
        public static Cond UInt64(Guid f, ulong v) => new(f, MatchEqual, TypeUInt64, 0, BitConverter.GetBytes(v), IntPtr.Zero);
        public static Cond Blob(Guid f, IntPtr blob) => new(f, MatchEqual, TypeByteBlob, 0, null, blob);

        public static Cond V4(Guid f, IPAddress addr, IPAddress mask)
        {
            // FWP_V4_ADDR_AND_MASK holds host-order UINT32s.
            var a = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(addr.GetAddressBytes());
            var m = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(mask.GetAddressBytes());
            return new(f, MatchEqual, TypeV4Mask, 0, [.. BitConverter.GetBytes(a), .. BitConverter.GetBytes(m)], IntPtr.Zero);
        }

        public static Cond V6(Guid f, IPAddress addr, byte prefix) =>
            new(f, MatchEqual, TypeV6Mask, 0, [.. addr.GetAddressBytes(), prefix], IntPtr.Zero);

        public FWPM_FILTER_CONDITION0 ToNative(List<IntPtr> allocations)
        {
            ulong value;
            if (Pointer != IntPtr.Zero)
            {
                value = (ulong)Pointer.ToInt64();
            }
            else if (Bytes is not null)
            {
                var mem = Marshal.AllocHGlobal(Bytes.Length);
                allocations.Add(mem);
                Marshal.Copy(Bytes, 0, mem, Bytes.Length);
                value = (ulong)mem.ToInt64();
            }
            else
            {
                value = Scalar;
            }
            return new FWPM_FILTER_CONDITION0 { fieldKey = Field, matchType = Match, valueType = Type, value = value };
        }
    }

    // ---------- engine session ----------

    private sealed class Engine : IDisposable
    {
        public IntPtr Handle { get; private init; }

        public static Engine Open()
        {
            var rc = Native.FwpmEngineOpen0(null, RpcCAuthnWinNt, IntPtr.Zero, IntPtr.Zero, out var h);
            if (rc != 0)
            {
                throw new Win32ExceptionWithCode("FwpmEngineOpen0", rc);
            }
            return new Engine { Handle = h };
        }

        public void Begin() => Check(Native.FwpmTransactionBegin0(Handle, 0), "FwpmTransactionBegin0");

        public void Commit() => Check(Native.FwpmTransactionCommit0(Handle), "FwpmTransactionCommit0");

        public void Abort() => Native.FwpmTransactionAbort0(Handle);

        public void Dispose() => Native.FwpmEngineClose0(Handle);

        private static void Check(uint rc, string what)
        {
            if (rc != 0)
            {
                throw new Win32ExceptionWithCode(what, rc);
            }
        }
    }

    public sealed class Win32ExceptionWithCode(string api, uint code) : Exception($"{api} failed: 0x{code:X8}")
    {
        public uint Code { get; } = code;
    }

    // ---------- native structures (x64 layouts, from fwpmtypes.h / fwptypes.h) ----------

    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct FWPM_SUBLAYER0
    {
        [FieldOffset(0)] public Guid subLayerKey;
        [FieldOffset(16)] public IntPtr displayName;
        [FieldOffset(24)] public IntPtr displayDescription;
        [FieldOffset(32)] public uint flags;
        [FieldOffset(40)] public IntPtr providerKey;
        [FieldOffset(48)] public uint providerDataSize;
        [FieldOffset(56)] public IntPtr providerData;
        [FieldOffset(64)] public ushort weight;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct FWPM_FILTER_CONDITION0
    {
        [FieldOffset(0)] public Guid fieldKey;
        [FieldOffset(16)] public uint matchType;
        [FieldOffset(24)] public uint valueType;
        [FieldOffset(32)] public ulong value; // scalar, or pointer for UINT64 / blob / address+mask
    }

    [StructLayout(LayoutKind.Explicit, Size = 200)]
    private struct FWPM_FILTER0
    {
        [FieldOffset(0)] public Guid filterKey;
        [FieldOffset(16)] public IntPtr displayName;
        [FieldOffset(24)] public IntPtr displayDescription;
        [FieldOffset(32)] public uint flags;
        [FieldOffset(40)] public IntPtr providerKey;
        [FieldOffset(48)] public uint providerDataSize;
        [FieldOffset(56)] public IntPtr providerData;
        [FieldOffset(64)] public Guid layerKey;
        [FieldOffset(80)] public Guid subLayerKey;
        [FieldOffset(96)] public uint weightType;
        [FieldOffset(104)] public ulong weightValue;
        [FieldOffset(112)] public uint numFilterConditions;
        [FieldOffset(120)] public IntPtr filterCondition;
        [FieldOffset(128)] public uint actionType;
        [FieldOffset(132)] public Guid actionFilterType;
        [FieldOffset(152)] public ulong rawContext;
        [FieldOffset(168)] public IntPtr reserved;
        [FieldOffset(176)] public ulong filterId;
    }

    private static class Native
    {
        [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
        public static extern uint FwpmEngineOpen0(string? serverName, uint authnService, IntPtr authIdentity, IntPtr session, out IntPtr engineHandle);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmEngineClose0(IntPtr engineHandle);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmTransactionBegin0(IntPtr engineHandle, uint flags);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmTransactionCommit0(IntPtr engineHandle);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmTransactionAbort0(IntPtr engineHandle);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmSubLayerAdd0(IntPtr engineHandle, ref FWPM_SUBLAYER0 subLayer, IntPtr sd);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmSubLayerDeleteByKey0(IntPtr engineHandle, ref Guid key);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmSubLayerGetByKey0(IntPtr engineHandle, ref Guid key, out IntPtr subLayer);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmFilterAdd0(IntPtr engineHandle, ref FWPM_FILTER0 filter, IntPtr sd, out ulong id);

        [DllImport("fwpuclnt.dll")]
        public static extern uint FwpmFilterDeleteByKey0(IntPtr engineHandle, ref Guid key);

        [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
        public static extern uint FwpmGetAppIdFromFileName0(string fileName, out IntPtr appId);

        [DllImport("fwpuclnt.dll")]
        public static extern void FwpmFreeMemory0(ref IntPtr p);

        [DllImport("iphlpapi.dll", CharSet = CharSet.Unicode)]
        internal static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int ipVersion, int tableClass, uint reserved);

        [DllImport("iphlpapi.dll")]
        internal static extern uint SetTcpEntry(int[] row);

        [DllImport("iphlpapi.dll", CharSet = CharSet.Unicode)]
        internal static extern int ConvertInterfaceAliasToLuid(string interfaceAlias, out ulong interfaceLuid);
    }
}

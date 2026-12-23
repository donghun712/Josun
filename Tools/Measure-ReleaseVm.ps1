param(
    [Parameter(Mandatory)][ValidatePattern('^\d{8}-\d{6}-\d{3}$')][string]$Run,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9-]+$')][string]$Label,
    [switch]$ReservationDetail
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$destination = (Resolve-Path (Join-Path $root "Reports/ReleaseDenseTrips/$Run")).Path
$exe = (Resolve-Path (Join-Path $root 'Build/Release/Joseon.exe')).Path
$player = @(Get-CimInstance Win32_Process -Filter "Name='Joseon.exe'" | Where-Object {
    $_.ExecutablePath -eq $exe -and $_.CommandLine.Contains('--fixed-roster') -and
    $_.CommandLine.Contains('--natural-roundtrips') -and $_.CommandLine.Contains("FixedLong-$Label.log")
})
if ($player.Count -ne 1) { throw 'Expected exactly one matching isolated release player.' }

# Query only region descriptors. No process contents are read or modified.
Add-Type -TypeDefinition @'
using System;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class ReleaseVmCounters {
    [StructLayout(LayoutKind.Sequential)]
    struct Region {
        public IntPtr start, allocation;
        public uint allocationProtect;
        public UIntPtr size;
        public uint state, protect, type;
    }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern UIntPtr VirtualQueryEx(IntPtr process, IntPtr address, out Region region, UIntPtr length);
    // Follow anonymous reservations by a local sequence number instead of exporting process addresses.
    sealed class Reservation { public int number; public long size, committed; }
    static Dictionary<long,Reservation> previous = new Dictionary<long,Reservation>();
    static int lastNumber;
    public static string Snapshot(int id, bool detail) {
        var handle = OpenProcess(0x0400, false, id); // PROCESS_QUERY_INFORMATION
        if (handle == IntPtr.Zero) throw new InvalidOperationException("Cannot query release player.");
        try {
            var size = new UIntPtr((uint)Marshal.SizeOf(typeof(Region)));
            long address = 0, privateBytes = 0, mappedBytes = 0, imageBytes = 0, reserved = 0;
            int regions = 0;
            var current = detail ? new Dictionary<long,Reservation>() : null;
            Region region;
            while (VirtualQueryEx(handle, new IntPtr(address), out region, size) != UIntPtr.Zero) {
                long length = (long)region.size.ToUInt64();
                long next = region.start.ToInt64() + length;
                if (length <= 0 || next <= address) break;
                address = next;
                if (region.state == 0x2000 && region.type == 0x20000) reserved += length;
                if (detail && region.type == 0x20000 && (region.state == 0x1000 || region.state == 0x2000)) {
                    var key = region.allocation.ToInt64();
                    if (!current.TryGetValue(key,out var reservation)) {
                        reservation = new Reservation {number = previous.TryGetValue(key,out var old) ? old.number : ++lastNumber};
                        current.Add(key,reservation);
                    }
                    reservation.size += length;
                    if (region.state == 0x1000) reservation.committed += length;
                }
                if (region.state != 0x1000) continue;
                regions++;
                if (region.type == 0x20000) privateBytes += length;
                else if (region.type == 0x40000) mappedBytes += length;
                else if (region.type == 0x1000000) imageBytes += length;
            }
            if (detail) {
                var lines = new List<string>();
                var stamp = DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);
                foreach (var pair in current) {
                    var v = pair.Value;
                    previous.TryGetValue(pair.Key, out var old);
                    if (v.size >= 1048576 && (old == null || old.committed != v.committed || old.size != v.size))
                        lines.Add(string.Format(CultureInfo.InvariantCulture,"{0}\t{1}\t{2}\t{3}",stamp,v.number,v.size/1024,v.committed/1024));
                }
                foreach (var pair in previous)
                    if (pair.Value.size >= 1048576 && !current.ContainsKey(pair.Key))
                        lines.Add(stamp+"\t"+pair.Value.number+"\t0\t0");
                previous = current;
                return string.Join(Environment.NewLine,lines);
            }
            using (var p = Process.GetProcessById(id)) {
                return string.Format(CultureInfo.InvariantCulture,
                    "{0:o}\t{1:F1}\t{2:F1}\t{3:F1}\t{4:F1}\t{5:F1}\t{6:F1}\t{7}\t{8}\t{9}",
                    DateTime.UtcNow, p.PrivateMemorySize64 / 1048576d, privateBytes / 1048576d,
                    mappedBytes / 1048576d, imageBytes / 1048576d, reserved / 1048576d,
                    p.WorkingSet64 / 1048576d, p.HandleCount, p.Threads.Count, regions);
            }
        } finally { CloseHandle(handle); }
    }
}
'@
$process = Get-Process -Id $player[0].ProcessId
$name = if ($ReservationDetail) { 'windows-reservations.tsv' } else { 'windows-regions.tsv' }
$outPath = Join-Path $destination $name
$writer = [IO.StreamWriter]::new($outPath, $false)
try {
    if ($ReservationDetail) { $writer.WriteLine("utc`treservation`taddressSpaceKiB`tcommittedKiB") }
    else { $writer.WriteLine("utc`tprocessPrivateMiB`tprivateCommitMiB`tmappedCommitMiB`timageCommitMiB`tprivateReserveMiB`tworkingMiB`thandles`tthreads`tregions") }
    do {
        $sample = [ReleaseVmCounters]::Snapshot($process.Id, $ReservationDetail.IsPresent)
        if ($sample) { $writer.WriteLine($sample) }
        $writer.Flush()
    } while (-not $process.WaitForExit(30000))
} finally { $writer.Dispose(); $process.Dispose() }

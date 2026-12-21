using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("1.2.2.0")]

namespace MuramasaHorizontalPatch
{
    static class CryptoZlib
    {
        public static readonly byte[] MURAMASA_TABLE = new byte[] {
            0x48, 0xE8, 0xD3, 0x11, 0x1D, 0x58, 0xEA, 0xE5, 0x23, 0xBD, 0x41, 0xC0, 0x86, 0x6A, 0x0A, 0xB3,
            0xE9, 0x26, 0xAE, 0x90, 0xBF, 0x92, 0x02, 0x55, 0x06, 0x61, 0xAF, 0xF1, 0x76, 0xF0, 0x96, 0x91,
            0x34, 0x40, 0x30, 0xA6, 0x15, 0x1E, 0x89, 0x09, 0x7E, 0x2E, 0x63, 0x8B, 0xA1, 0x43, 0x9E, 0x51,
            0xB5, 0xFA, 0xB2, 0x93, 0xE7, 0xD1, 0xBA, 0x33, 0xE2, 0x9F, 0xF6, 0x56, 0xCC, 0x67, 0x71, 0xBC,
            0xED, 0x08, 0xDC, 0xE0, 0xC6, 0xD6, 0xFC, 0x21, 0x99, 0x0E, 0x5F, 0xF2, 0xB4, 0xDB, 0x84, 0xD7,
            0xA7, 0x2A, 0x82, 0x3F, 0xEC, 0x6D, 0xA8, 0x62, 0x5E, 0x8A, 0x28, 0x00, 0xE4, 0x36, 0xFD, 0x8C,
            0x65, 0xA9, 0x39, 0xB7, 0x25, 0x7B, 0x7F, 0xA5, 0x10, 0x2C, 0x54, 0x3B, 0x74, 0xC9, 0x4A, 0x53,
            0xCE, 0xFE, 0xE1, 0x2B, 0xD9, 0x3D, 0xDF, 0x22, 0x3E, 0xD2, 0xB6, 0x8D, 0x8E, 0x72, 0xC4, 0x0D,
            0x52, 0x88, 0x85, 0xB0, 0x7C, 0xD0, 0x6C, 0x31, 0xB8, 0x13, 0x46, 0xAB, 0xF3, 0x81, 0x5C, 0x01,
            0xCB, 0xC2, 0xF5, 0xFB, 0x20, 0xA4, 0x47, 0xD5, 0xB9, 0x4C, 0x3A, 0x77, 0x3C, 0x44, 0x2D, 0x19,
            0x14, 0x5A, 0x45, 0x0B, 0xD8, 0xDD, 0xF7, 0x07, 0xCF, 0xDA, 0x0F, 0x32, 0x38, 0x37, 0x9C, 0x75,
            0x24, 0x57, 0x05, 0xCD, 0xBB, 0xF4, 0xCA, 0x69, 0x03, 0xA3, 0xBE, 0x49, 0xEE, 0x17, 0x1F, 0x59,
            0x7A, 0x78, 0x1C, 0xC8, 0xC7, 0x7D, 0x66, 0x5B, 0x35, 0x04, 0x9A, 0x64, 0xAA, 0x9D, 0x4D, 0x83,
            0x42, 0xC3, 0xDE, 0x1A, 0x50, 0x6F, 0xFF, 0x6E, 0x0C, 0x2F, 0xAD, 0x94, 0xA2, 0x97, 0x9B, 0xC5,
            0x70, 0x79, 0xC1, 0xEF, 0x98, 0xA0, 0xF9, 0xEB, 0x80, 0xF8, 0x73, 0x27, 0x18, 0x6B, 0x29, 0xAC,
            0x4B, 0x16, 0x68, 0x12, 0xE3, 0x95, 0x4E, 0xD4, 0x8F, 0x87, 0xE6, 0x5D, 0x1B, 0xB1, 0x4F, 0x60
        };

        public static readonly byte[] INV_TABLE = new byte[256];

        static CryptoZlib()
        {
            for (int i = 0; i < 256; i++)
                INV_TABLE[MURAMASA_TABLE[i]] = (byte)i;
        }

        public static byte[] ZlibDecompress(byte[] data, int expectedSize)
        {
            if (data.Length < 6 || data[0] != 0x78)
                throw new InvalidDataException("Invalid zlib header");
            using (var msIn = new MemoryStream(data, 2, data.Length - 6))
            using (var ds = new DeflateStream(msIn, CompressionMode.Decompress))
            using (var msOut = new MemoryStream(expectedSize))
            {
                ds.CopyTo(msOut);
                byte[] res = msOut.ToArray();
                if (res.Length != expectedSize)
                    throw new InvalidDataException("Decompressed size mismatch: " + res.Length + " != " + expectedSize);
                return res;
            }
        }

        public static byte[] ZlibCompress(byte[] raw)
        {
            uint s1 = 1, s2 = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                s1 = (s1 + raw[i]) % 65521;
                s2 = (s2 + s1) % 65521;
            }
            uint adler = (s2 << 16) | s1;

            using (var ms = new MemoryStream())
            {
                ms.WriteByte(0x78);
                ms.WriteByte(0x9C);
                using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, true))
                {
                    ds.Write(raw, 0, raw.Length);
                }
                ms.WriteByte((byte)((adler >> 24) & 0xFF));
                ms.WriteByte((byte)((adler >> 16) & 0xFF));
                ms.WriteByte((byte)((adler >> 8) & 0xFF));
                ms.WriteByte((byte)(adler & 0xFF));
                return ms.ToArray();
            }
        }
    }

    class NpaEntry
    {
        public byte[] NameBytes;
        public byte EntryType; // 1 = dir, 2 = file
        public uint EntryId;
        public byte[] Content;
    }

    class NpaArchive
    {
        public int Key1;
        public int Key2;
        public byte Comp;
        public byte Enc;
        public List<NpaEntry> Entries = new List<NpaEntry>();

        private static byte HeaderCrypt(int k1, int k2, int curnum, int curfile)
        {
            unchecked
            {
                long temp = (long)k1 * (long)k2;
                long key = 0xFCL * curnum;
                key -= (temp >> 24);
                key -= (temp >> 16);
                key -= (temp >> 8);
                key -= (temp & 0xFFL);
                key -= (curfile >> 24);
                key -= (curfile >> 16);
                key -= (curfile >> 8);
                key -= curfile;
                return (byte)(key & 0xFFL);
            }
        }

        private static byte FileKey(int k1, int k2, byte[] nameBytes, uint origSize)
        {
            unchecked
            {
                long k = 0x87654321L;
                for (int i = 0; i < nameBytes.Length; i++)
                    k -= nameBytes[i];
                long key = k * nameBytes.Length;
                key += (long)k1 * (long)k2;
                key *= (long)origSize;
                return (byte)(key & 0xFFL);
            }
        }

        public static NpaArchive ReadFull(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 41 || data[0] != 'N' || data[1] != 'P' || data[2] != 'A' || data[3] != 1)
                throw new InvalidDataException("Not a valid NPA v1 archive: " + path);

            var arc = new NpaArchive();
            arc.Key1 = BitConverter.ToInt32(data, 7);
            arc.Key2 = BitConverter.ToInt32(data, 11);
            arc.Comp = data[15];
            arc.Enc = data[16];
            uint total = BitConverter.ToUInt32(data, 17);
            uint hsize = BitConverter.ToUInt32(data, 37);
            long dataBase = 41L + hsize;

            int pos = 41;
            for (int i = 0; i < (int)total; i++)
            {
                int nlen = BitConverter.ToInt32(data, pos);
                pos += 4;
                byte[] nameBytes = new byte[nlen];
                for (int j = 0; j < nlen; j++)
                    nameBytes[j] = (byte)((data[pos + j] + HeaderCrypt(arc.Key1, arc.Key2, j, i)) & 0xFF);
                pos += nlen;

                byte etype = data[pos];
                uint eid = BitConverter.ToUInt32(data, pos + 1);
                uint offset = BitConverter.ToUInt32(data, pos + 5);
                uint csize = BitConverter.ToUInt32(data, pos + 9);
                uint usize = BitConverter.ToUInt32(data, pos + 13);
                pos += 17;

                byte[] content = null;
                if (etype == 2)
                {
                    byte[] raw = new byte[csize];
                    Buffer.BlockCopy(data, (int)(dataBase + offset), raw, 0, (int)csize);
                    if (arc.Enc != 0)
                    {
                        byte fk = FileKey(arc.Key1, arc.Key2, nameBytes, usize);
                        int lim = Math.Min((int)csize, 0x1000 + nlen);
                        for (int j = 0; j < lim; j++)
                            raw[j] = (byte)((CryptoZlib.MURAMASA_TABLE[raw[j]] - fk - j) & 0xFF);
                    }
                    content = (arc.Comp != 0) ? CryptoZlib.ZlibDecompress(raw, (int)usize) : raw;
                }

                arc.Entries.Add(new NpaEntry {
                    NameBytes = nameBytes,
                    EntryType = etype,
                    EntryId = eid,
                    Content = content
                });
            }
            return arc;
        }

        /// <summary>
        /// Streaming extraction for huge archives like cg.npa (1.3 GB) without loading the archive into RAM.
        /// Matches target relative paths case-insensitively (using ASCII backslash paths).
        /// </summary>
        public static Dictionary<string, byte[]> ExtractSelected(string path, IEnumerable<string> lowerTargets)
        {
            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in lowerTargets) wanted.Add(t);
            var results = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                byte[] hdr = br.ReadBytes(41);
                if (hdr.Length < 41 || hdr[0] != 'N' || hdr[1] != 'P' || hdr[2] != 'A' || hdr[3] != 1)
                    throw new InvalidDataException("Not a valid NPA v1 archive: " + path);

                int k1 = BitConverter.ToInt32(hdr, 7);
                int k2 = BitConverter.ToInt32(hdr, 11);
                byte comp = hdr[15];
                byte enc = hdr[16];
                uint total = BitConverter.ToUInt32(hdr, 17);
                uint hsize = BitConverter.ToUInt32(hdr, 37);
                long dataBase = 41L + hsize;

                byte[] table = br.ReadBytes((int)hsize);
                int pos = 0;
                for (int i = 0; i < (int)total && results.Count < wanted.Count; i++)
                {
                    int nlen = BitConverter.ToInt32(table, pos);
                    pos += 4;
                    byte[] nameBytes = new byte[nlen];
                    for (int j = 0; j < nlen; j++)
                        nameBytes[j] = (byte)((table[pos + j] + HeaderCrypt(k1, k2, j, i)) & 0xFF);
                    pos += nlen;

                    byte etype = table[pos];
                    uint offset = BitConverter.ToUInt32(table, pos + 5);
                    uint csize = BitConverter.ToUInt32(table, pos + 9);
                    uint usize = BitConverter.ToUInt32(table, pos + 13);
                    pos += 17;

                    if (etype != 2) continue;
                    string asciiName = Encoding.ASCII.GetString(nameBytes);
                    if (!wanted.Contains(asciiName)) continue;

                    fs.Seek(dataBase + (long)offset, SeekOrigin.Begin);
                    byte[] raw = br.ReadBytes((int)csize);
                    if (enc != 0)
                    {
                        byte fk = FileKey(k1, k2, nameBytes, usize);
                        int lim = Math.Min((int)csize, 0x1000 + nlen);
                        for (int j = 0; j < lim; j++)
                            raw[j] = (byte)((CryptoZlib.MURAMASA_TABLE[raw[j]] - fk - j) & 0xFF);
                    }
                    byte[] content = (comp != 0) ? CryptoZlib.ZlibDecompress(raw, (int)usize) : raw;
                    results[asciiName.ToLowerInvariant()] = content;
                }
            }
            return results;
        }

        public void WriteFull(string outPath)
        {
            uint dcnt = 0, fcnt = 0;
            int total = Entries.Count;
            var payloads = new byte[total][];
            var offsets = new uint[total];
            var csizes = new uint[total];
            var usizes = new uint[total];
            uint curOff = 0;

            for (int i = 0; i < total; i++)
            {
                var ent = Entries[i];
                if (ent.EntryType == 1)
                {
                    dcnt++;
                    payloads[i] = null;
                }
                else
                {
                    fcnt++;
                    uint usize = (uint)ent.Content.Length;
                    byte[] raw = (Comp != 0) ? CryptoZlib.ZlibCompress(ent.Content) : (byte[])ent.Content.Clone();
                    uint csize = (uint)raw.Length;
                    if (Enc != 0)
                    {
                        byte fk = FileKey(Key1, Key2, ent.NameBytes, usize);
                        int lim = Math.Min((int)csize, 0x1000 + ent.NameBytes.Length);
                        for (int j = 0; j < lim; j++)
                            raw[j] = CryptoZlib.INV_TABLE[(raw[j] + fk + j) & 0xFF];
                    }
                    offsets[i] = curOff;
                    csizes[i] = csize;
                    usizes[i] = usize;
                    payloads[i] = raw;
                    curOff += csize;
                }
            }

            byte[] tableBytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                for (int i = 0; i < total; i++)
                {
                    var ent = Entries[i];
                    int nlen = ent.NameBytes.Length;
                    bw.Write(nlen);
                    for (int j = 0; j < nlen; j++)
                        bw.Write((byte)((ent.NameBytes[j] - HeaderCrypt(Key1, Key2, j, i)) & 0xFF));
                    bw.Write(ent.EntryType);
                    bw.Write(ent.EntryId);
                    bw.Write(offsets[i]);
                    bw.Write(csizes[i]);
                    bw.Write(usizes[i]);
                }
                tableBytes = ms.ToArray();
            }

            string tmp = outPath + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(new byte[] { (byte)'N', (byte)'P', (byte)'A', 1, 0, 0, 0 });
                bw.Write(Key1);
                bw.Write(Key2);
                bw.Write(Comp);
                bw.Write(Enc);
                bw.Write((uint)total);
                bw.Write(dcnt);
                bw.Write(fcnt);
                bw.Write(new byte[8]);
                bw.Write((uint)tableBytes.Length);
                bw.Write(tableBytes);
                for (int i = 0; i < total; i++)
                {
                    if (payloads[i] != null)
                        bw.Write(payloads[i]);
                }
            }
            if (File.Exists(outPath)) File.Delete(outPath);
            File.Move(tmp, outPath);
        }
    }

    static class PatchEngine
    {
        private static readonly Encoding GBK = Encoding.GetEncoding(936);

        private static string ReplaceFunctionExact(string text, string funcName, string newFuncCode, int occurrence = 1)
        {
            var lines = SplitLinesKeepEnds(text);
            bool inBlockComment = false;
            int found = 0;
            var rx = new Regex("^function\\s+" + Regex.Escape(funcName) + "\\s*\\(");

            for (int i = 0; i < lines.Count; i++)
            {
                string s = lines[i].Trim();
                if (!inBlockComment && s.StartsWith("/*"))
                {
                    if (s.IndexOf("*/", 2, StringComparison.Ordinal) < 0)
                        inBlockComment = true;
                    continue;
                }
                if (inBlockComment)
                {
                    if (s.Contains("*/"))
                        inBlockComment = false;
                    continue;
                }
                if (rx.IsMatch(s))
                {
                    found++;
                    if (found == occurrence)
                    {
                        int start = i;
                        int depth = 0;
                        bool started = false;
                        int end = -1;
                        while (i < lines.Count)
                        {
                            string line = lines[i];
                            int cm = line.IndexOf("//", StringComparison.Ordinal);
                            string codePart = (cm >= 0) ? line.Substring(0, cm) : line;
                            for (int c = 0; c < codePart.Length; c++)
                            {
                                if (codePart[c] == '{') { depth++; started = true; }
                                else if (codePart[c] == '}') { depth--; }
                            }
                            if (started && depth == 0)
                            {
                                end = i;
                                break;
                            }
                            i++;
                        }
                        if (end < 0)
                            throw new InvalidOperationException("Unclosed brace in function " + funcName);

                        var sbOrig = new StringBuilder();
                        for (int k = start; k <= end; k++) sbOrig.Append(lines[k]);
                        int origBlen = GBK.GetByteCount(sbOrig.ToString());

                        string norm = newFuncCode.Trim('\r', '\n').Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n") + "\r\n";
                        int newBlen = GBK.GetByteCount(norm);
                        if (newBlen > origBlen)
                            throw new InvalidOperationException(string.Format(
                                "Function {0} (occ={1}) grew too big: new={2} > orig={3}", funcName, occurrence, newBlen, origBlen));

                        int pad = origBlen - newBlen;
                        string padded = norm.Substring(0, norm.Length - 2) + new string(' ', pad) + "\r\n";
                        if (GBK.GetByteCount(padded) != origBlen)
                            throw new InvalidOperationException("Byte padding verification failed for " + funcName);

                        lines.RemoveRange(start, end - start + 1);
                        lines.Insert(start, padded);
                        return string.Concat(lines);
                    }
                }
            }
            throw new InvalidOperationException("Function not found: " + funcName + " (occ=" + occurrence + ")");
        }

        private static List<string> SplitLinesKeepEnds(string text)
        {
            var res = new List<string>();
            int pos = 0;
            while (pos < text.Length)
            {
                int nl = text.IndexOf('\n', pos);
                if (nl < 0)
                {
                    res.Add(text.Substring(pos));
                    break;
                }
                res.Add(text.Substring(pos, nl - pos + 1));
                pos = nl + 1;
            }
            return res;
        }

        public static byte[] PatchFunctionNss(byte[] rawBytes)
        {
            int origLen = rawBytes.Length;
            string text = GBK.GetString(rawBytes);

            // 1. Patch LoadBox() in-place preserving exact byte length
            var lines = SplitLinesKeepEnds(text);
            int lbStart = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Trim().StartsWith("function LoadBox(", StringComparison.Ordinal))
                { lbStart = i; break; }
            }
            if (lbStart < 0) throw new InvalidOperationException("LoadBox() not found in function.nss");

            int depth = 0, lbEnd = lbStart;
            bool started = false;
            for (int i = lbStart; i < lines.Count; i++)
            {
                int cm = lines[i].IndexOf("//", StringComparison.Ordinal);
                string cp = (cm >= 0) ? lines[i].Substring(0, cm) : lines[i];
                foreach (char ch in cp)
                {
                    if (ch == '{') { depth++; started = true; }
                    else if (ch == '}') { depth--; }
                }
                if (started && depth == 0) { lbEnd = i; break; }
            }
            var sbLb = new StringBuilder();
            for (int i = lbStart; i <= lbEnd; i++) sbLb.Append(lines[i]);
            string lbNew = sbLb.ToString();

            string oldBoxH =
                "\tCreateTexture(\"boxH\", 20000, 264, InBottom, \"cg/sys/adv/THTextWindow.png\");\r\n" +
                "\tSetAlias(\"boxH\", \"boxH\");\r\n" +
                "\tFade(\"boxH\",0,0,null,false);\r\n" +
                "\tRequest(\"boxH\", Lock);\r\n" +
                "\tRequest(\"boxH\", Hideable);\r\n" +
                "\tMove(\"boxH\", 0, @0, @+4, null, true);\r\n" +
                "\r\n" +
                "\tCreateTexture(\"boxTH\", 20000, 224, InBottom, \"cg/sys/adv/THTextWindow_Fw.png\");\r\n" +
                "\tSetAlias(\"boxTH\", \"boxTH\");\r\n" +
                "\tFade(\"boxTH\",0,0,null,false);\r\n" +
                "\tRequest(\"boxTH\", Lock);\r\n" +
                "\tRequest(\"boxTH\", Hideable);\r\n" +
                "\tMove(\"boxTH\", 0, @0, @+4, null, true);";

            string newBoxH =
                "CreateTexture(\"boxH\",20000,112,InBottom,\"cg2/sys/adv/thtextwindow_wide.png\");" +
                "SetAlias(\"boxH\",\"boxH\");Fade(\"boxH\",0,0,null,false);Request(\"boxH\",Lock);Request(\"boxH\",Hideable);Move(\"boxH\",0,@0,@+4,null,true);\r\n" +
                "CreateTexture(\"boxTH\",20000,112,InBottom,\"cg2/sys/adv/thtextwindow_fw_wide.png\");" +
                "SetAlias(\"boxTH\",\"boxTH\");Fade(\"boxTH\",0,0,null,false);Request(\"boxTH\",Lock);Request(\"boxTH\",Hideable);Move(\"boxTH\",0,@0,@+4,null,true);";

            int idxH = lbNew.IndexOf(oldBoxH, StringComparison.Ordinal);
            if (idxH < 0) throw new InvalidOperationException("Original boxH/boxTH block not found in LoadBox()");
            lbNew = lbNew.Substring(0, idxH) + newBoxH + lbNew.Substring(idxH + oldBoxH.Length);

            var boxSpecs = new[] {
                new[] { "boxCC", "cg2/sys/adv/thtextwindow_wide.png" },
                new[] { "boxCT", "cg2/sys/adv/thtextwindow_fw_wide.png" },
                new[] { "boxRR", "cg2/sys/adv/thtextwindow_wide.png" },
                new[] { "boxRT", "cg2/sys/adv/thtextwindow_fw_wide.png" },
                new[] { "boxLL", "cg2/sys/adv/thtextwindow_wide.png" },
                new[] { "boxLT", "cg2/sys/adv/thtextwindow_fw_wide.png" }
            };
            foreach (var spec in boxSpecs)
            {
                string bn = spec[0], tex = spec[1];
                var pat = new Regex(
                    "\tCreateTexture\\(\"" + bn + "\", 20000, Center, (?:40|0), \"cg/sys/adv/TextWindow(?:_Fw)?\\.png\"\\);\r\n" +
                    "\tSetAlias\\(\"" + bn + "\", \"" + bn + "\"\\);\r\n" +
                    "\tFade\\(\"" + bn + "\",0,0,null,false\\);\r\n" +
                    "\tRequest\\(\"" + bn + "\", Lock\\);\r\n" +
                    "\tRequest\\(\"" + bn + "\", Hideable\\);\r\n" +
                    "(?:\r\n)?" +
                    "\tMove\\(\"" + bn + "\", 0, @[+-]\\d+, @0, null, true\\);");
                string repl =
                    "CreateTexture(\"" + bn + "\",20000,112,InBottom,\"" + tex + "\");" +
                    "SetAlias(\"" + bn + "\",\"" + bn + "\");Fade(\"" + bn + "\",0,0,null,false);" +
                    "Request(\"" + bn + "\",Lock);Request(\"" + bn + "\",Hideable);Move(\"" + bn + "\",0,@0,@+4,null,true);";
                if (!pat.IsMatch(lbNew)) throw new InvalidOperationException("Failed to match " + bn + " in LoadBox()");
                lbNew = pat.Replace(lbNew, repl, 1);
            }

            string ltMarker = "Move(\"boxLT\",0,@0,@+4,null,true);";
            int idxLt = lbNew.IndexOf(ltMarker, StringComparison.Ordinal);
            if (idxLt < 0) throw new InvalidOperationException("boxLT marker not found");
            lbNew = lbNew.Substring(0, idxLt) + ltMarker + "$WBI=true;$WBI2=true;" + lbNew.Substring(idxLt + ltMarker.Length);
            text = ReplaceFunctionExact(text, "LoadBox", lbNew);

            string upgradeBoxes =
                "Fade(\"@boxCC\",0,0,null,false);Fade(\"@boxCT\",0,0,null,false);" +
                "Fade(\"@boxRR\",0,0,null,false);Fade(\"@boxRT\",0,0,null,false);" +
                "Fade(\"@boxLL\",0,0,null,false);Fade(\"@boxLT\",0,0,null,false);" +
                "if(!$WBI){$WBI=true;" +
                "Request(\"@boxH\",UnLock);Delete(\"@boxH\");" +
                "Request(\"@boxTH\",UnLock);Delete(\"@boxTH\");" +
                "CreateTexture(\"boxH\",20000,112,InBottom,\"cg2/sys/adv/thtextwindow_wide.png\");" +
                "SetAlias(\"boxH\",\"boxH\");Fade(\"boxH\",0,0,null,false);Request(\"boxH\",Lock);Request(\"boxH\",Hideable);Move(\"boxH\",0,@0,@+4,null,true);" +
                "CreateTexture(\"boxTH\",20000,112,InBottom,\"cg2/sys/adv/thtextwindow_fw_wide.png\");" +
                "SetAlias(\"boxTH\",\"boxTH\");Fade(\"boxTH\",0,0,null,false);Request(\"boxTH\",Lock);Request(\"boxTH\",Hideable);Move(\"boxTH\",0,@0,@+4,null,true);}";

            text = ReplaceFunctionExact(text, "SetTextEXH",
@"function SetTextEXH()
{
PrepareWideBox();
if(!$WBI2){$WBI2=true;Request(""@box0/*"",UnLock);Delete(""@box0/*"");}
SetFont(""黑体"",20,#FFFFFF,#222222,500,RIGHTDOWN);
SetVertex(""$SYSTEM_present_text"",0,0);
if($FwH_text_Window==true){
LoadText(""$構文名"",""$SYSTEM_present_preprocess"",""$SYSTEM_present_text"",630,150,0,28);
Move(""$SYSTEM_present_text"",0,258,452,null,true);
}else{
LoadText(""$構文名"",""$SYSTEM_present_preprocess"",""$SYSTEM_present_text"",700,150,0,28);
Move(""$SYSTEM_present_text"",0,156,452,null,true);
}
Request(""$SYSTEM_present_text"",Lock);
Request(""$SYSTEM_present_text"",Hideable);
}");

            foreach (string fn in new[] { "SetTextEXC", "SetTextEXR", "SetTextEXL", "SetTextEXhyperR" })
            {
                text = ReplaceFunctionExact(text, fn,
                    "function " + fn + "()\r\n{\r\nSetTextEXH();\r\n}");
            }
            string close = "\r\nfunction CloseWideBox()\r\n{\r\nFade(\"@boxTH\",$BoxFadeTime,0,null,false);Fade(\"@boxH\",$BoxFadeTime,0,null,true);\r\n}";
            string prepare = "\r\nfunction PrepareWideBox()\r\n{\r\n" + upgradeBoxes + "\r\n}";

            text = ReplaceFunctionExact(text, "SetTextEXCColor",
@"function SetTextEXCColor($テキストカラー設定)
{
PrepareWideBox();
SetFont(""黑体"",20,$テキストカラー設定,#000000,500,RIGHTDOWN);
SetVertex(""$SYSTEM_present_text"",0,0);
if($FwH_text_Window==true){LoadText(""$構文名"",""$SYSTEM_present_preprocess"",""$SYSTEM_present_text"",630,150,0,28);Move(""$SYSTEM_present_text"",0,258,452,null,true);}
else{LoadText(""$構文名"",""$SYSTEM_present_preprocess"",""$SYSTEM_present_text"",700,150,0,28);Move(""$SYSTEM_present_text"",0,156,452,null,true);}
Request(""$SYSTEM_present_text"",Lock);Request(""$SYSTEM_present_text"",Hideable);
}");

            text = ReplaceFunctionExact(text, "SetTextA",
@"function SetTextA()
{
SetTextEXAH();
}");

            text = ReplaceFunctionExact(text, "TypeBeginHI",
@"function TypeBeginHI()
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;
$BoxFadeTime=150;$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;
if($FwH_text_Window==true){
if($FwH_text_Window_begin==true){$回想判定="""";Fade(""@Face_Sepia"",0,300,null,false);$FwH_text_Window_begin=false;FadeFwH($BoxFadeTime,false);Fade(""@boxH"",$BoxFadeTime,0,null,false);}
Fade(""@boxTH"",$BoxFadeTime,1000,null,true);
}else{Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,1000,null,true);}
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);
Request($textnumber,UnLock);Request($textnumber,Disused);Fade($textnumber,0,0,null,false);
BoxOut();
}");

            text = ReplaceFunctionExact(text, "TypeBeginHO",
@"function TypeBeginHO()
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;
$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);
Request($textnumber,UnLock);Request($textnumber,Disused);
if($FwH_text_Window==true){DeleteComic();$FaceWindow_Change=false;Fade(""@Face_Sepia"",$BoxFadeTime,0,null,false);DeleteFwH($BoxFadeTime,false);Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,0,null,true);Request(""@Face_Sepia"",Disused);}
else{Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH*"",$BoxFadeTime,0,null,true);}
}");

            text = ReplaceFunctionExact(text, "TypeBeginHIFO",
@"function TypeBeginHIFO()
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;
$BoxFadeTime=150;$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;
WaitText($textnumber,null);
if($FwH_text_Window==true){
if($FwH_text_Window_begin==true){$FwH_text_Window_begin=false;$回想="""";Fade(""@Face_Sepia"",0,300,null,false);FadeFwH($BoxFadeTime,false);Fade(""@boxH"",$BoxFadeTime,0,null,false);}
Fade(""@boxTH"",$BoxFadeTime,1000,null,true);
}else{Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,1000,null,true);}
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);
Request($textnumber,UnLock);Request($textnumber,Disused);Fade($textnumber,0,0,null,false);
DeleteComic();$FaceWindow_Change=false;Fade(""@Face_Sepia"",$BoxFadeTime,0,null,false);DeleteFwH($BoxFadeTime,false);Request(""@Face_Sepia"",Disused);
BoxOut();
}");

            text = ReplaceFunctionExact(text, "TypeBeginHIO",
@"function TypeBeginHIO()
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;
$BoxFadeTime=150;$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;
if($FwH_text_Window==true){
if($FwH_text_Window_begin==true){$FwH_text_Window_begin=false;$回想="""";Fade(""@Face_Sepia"",0,300,null,false);FadeFwH($BoxFadeTime,false);Fade(""@boxH"",$BoxFadeTime,0,null,false);}
Fade(""@boxTH"",$BoxFadeTime,1000,null,true);
}else{Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,1000,null,true);}
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);
Request($textnumber,UnLock);Request($textnumber,Disused);Fade($textnumber,0,0,null,false);
if($FwH_text_Window==true){DeleteComic();$FaceWindow_Change=false;Fade(""@Face_Sepia"",$BoxFadeTime,0,null,false);DeleteFwH($BoxFadeTime,false);Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,0,null,true);Request(""@Face_Sepia"",Disused);}
else{Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,0,null,true);}
BoxOut();
}");

            text = ReplaceFunctionExact(text, "TypeBeginTimeHI",
@"function TypeBeginTimeHI($TBFI_time)
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;
$BoxFadeTime=$TBFI_time;$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;
if($FwH_text_Window==true){
if($FwH_text_Window_begin==true){$回想判定="""";Fade(""@Face_Sepia"",0,300,null,false);$FwH_text_Window_begin=false;FadeFwH($BoxFadeTime,false);Fade(""@boxH"",$BoxFadeTime,0,null,false);}
Fade(""@boxTH"",$BoxFadeTime,1000,null,true);
}else{Fade(""@boxTH"",$BoxFadeTime,0,null,false);Fade(""@boxH"",$BoxFadeTime,1000,null,true);}
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);
Request($textnumber,UnLock);Request($textnumber,Disused);Fade($textnumber,0,0,null,false);
BoxOut();
}");

            text = ReplaceFunctionExact(text, "TypeBeginTimeHO",
@"function TypeBeginTimeHO($t)
{
$BoxFadeTime=$t;TypeBeginHO();
}");

            text = ReplaceFunctionExact(text, "TypeBeginTimeHIFO",
@"function TypeBeginTimeHIFO($t)
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;$BoxFadeTime=$t;$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;WaitText($textnumber,null);
if($FwH_text_Window==true){if($FwH_text_Window_begin==true){$FwH_text_Window_begin=false;$回想="""";Fade(""@Face_Sepia"",0,300,null,false);FadeFwH($t,false);Fade(""@boxH"",$t,0,null,false);}Fade(""@boxTH"",$t,1000,null,true);}
else{Fade(""@boxTH"",$t,0,null,false);Fade(""@boxH"",$t,1000,null,true);}
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);Request($textnumber,UnLock);Request($textnumber,Disused);Fade($textnumber,0,0,null,false);
DeleteComic();$FaceWindow_Change=false;Fade(""@Face_Sepia"",$t,0,null,false);DeleteFwH($t,false);Request(""@Face_Sepia"",Disused);BoxOut();
}");

            text = ReplaceFunctionExact(text, "TypeBeginTimeHIO",
@"function TypeBeginTimeHIO($t1,$t2)
{
$SYSTEM_position_x_text_icon=884;$SYSTEM_position_y_text_icon=554;$BoxFadeTime=$t1;$boxtype=$SYSTEM_present_preprocess;$textnumber=$SYSTEM_present_text;
if($FwH_text_Window==true){if($FwH_text_Window_begin==true){$FwH_text_Window_begin=false;$回想="""";Fade(""@Face_Sepia"",0,300,null,false);FadeFwH($t1,false);Fade(""@boxH"",$t1,0,null,false);}Fade(""@boxTH"",$t1,1000,null,true);}
else{Fade(""@boxTH"",$t1,0,null,false);Fade(""@boxH"",$t1,1000,null,true);}
if(!$PLACE_end){$SYSTEM_text_auto_lock=false;}
Request($textnumber,Enter);WaitText($textnumber,null);Request($textnumber,UnLock);Request($textnumber,Disused);Fade($textnumber,0,0,null,false);
if($FwH_text_Window==true){DeleteComic();$FaceWindow_Change=false;Fade(""@Face_Sepia"",$t2,0,null,false);DeleteFwH($t2,false);Fade(""@boxTH"",$t2,0,null,false);Fade(""@boxH"",$t2,0,null,true);Request(""@Face_Sepia"",Disused);}
else{Fade(""@boxTH"",$t2,0,null,false);Fade(""@boxH"",$t2,0,null,true);}
}");

            // Preserve Once timing, speed and exit semantics. Only change the window family.
            foreach (string name in new[] { "TypeBeginOnceI", "TypeBeginOnceIFO", "TypeBeginOnceO", "TypeBeginOnceIO", "TypeBeginCSI" })
            {
                int start = text.IndexOf("function " + name + "(", StringComparison.Ordinal);
                int end = start < 0 ? -1 : text.IndexOf("\n}", start, StringComparison.Ordinal);
                if (start < 0 || end < 0) throw new InvalidDataException("Missing " + name);
                string body = text.Substring(start, end + 2 - start)
                    .Replace("@boxCC\"", "@boxH\"").Replace("@boxCT\"", "@boxTH\"")
                    .Replace("FwC", "FwH").Replace(" = 452;", " = 884;").Replace(" = 333;", " = 884;")
                    .Replace(" = 550;", " = 554;").Replace(" = 560;", " = 554;")
                    .Replace("Fade(\"@boxC*\",$BoxFadeTime,0,null,true);",
                             "CloseWideBox();");
                text = ReplaceFunctionExact(text, name, body);
            }

            var redir0 = new[] {
                new[] { "TypeBeginCI", "TypeBeginHI" }, new[] { "TypeBeginRI", "TypeBeginHI" }, new[] { "TypeBeginLI", "TypeBeginHI" },
                new[] { "TypeBeginCO", "TypeBeginHO" }, new[] { "TypeBeginRO", "TypeBeginHO" }, new[] { "TypeBeginLO", "TypeBeginHO" },
                new[] { "TypeBeginCIFO", "TypeBeginHIFO" }, new[] { "TypeBeginRIFO", "TypeBeginHIFO" }, new[] { "TypeBeginLIFO", "TypeBeginHIFO" },
                new[] { "TypeBeginCIO", "TypeBeginHIO" }, new[] { "TypeBeginRIO", "TypeBeginHIO" }, new[] { "TypeBeginLIO", "TypeBeginHIO" },
                new[] { "TypeBeginEXIO", "TypeBeginHIO" }
            };
            foreach (var r in redir0)
                text = ReplaceFunctionExact(text, r[0], "function " + r[0] + "()\r\n{\r\n" + r[1] + "();\r\n}" + (r[0] == "TypeBeginCI" ? prepare : r[0] == "TypeBeginRI" ? close : ""));

            var redir1 = new[] {
                new[] { "TypeBeginTimeCI", "TypeBeginTimeHI" }, new[] { "TypeBeginTimeRI", "TypeBeginTimeHI" }, new[] { "TypeBeginTimeLI", "TypeBeginTimeHI" },
                new[] { "TypeBeginTimeCO", "TypeBeginTimeHO" }, new[] { "TypeBeginTimeRO", "TypeBeginTimeHO" }, new[] { "TypeBeginTimeLO", "TypeBeginTimeHO" },
                new[] { "TypeBeginTimeCIFO", "TypeBeginTimeHIFO" }, new[] { "TypeBeginTimeRIFO", "TypeBeginTimeHIFO" }, new[] { "TypeBeginTimeLIFO", "TypeBeginTimeHIFO" }
            };
            foreach (var r in redir1)
                text = ReplaceFunctionExact(text, r[0], "function " + r[0] + "($t)\r\n{\r\n" + r[1] + "($t);\r\n}");

            foreach (string src in new[] { "TypeBeginTimeCIO", "TypeBeginTimeRIO", "TypeBeginTimeLIO" })
                text = ReplaceFunctionExact(text, src, "function " + src + "($t1,$t2)\r\n{\r\nTypeBeginTimeHIO($t1,$t2);\r\n}");

            byte[] outBytes = GBK.GetBytes(text);
            if (outBytes.Length != origLen)
                throw new InvalidOperationException("function.nss length changed: " + outBytes.Length + " != " + origLen);
            return outBytes;
        }

        public static byte[] PatchFunctionStandNss(byte[] rawBytes)
        {
            int origLen = rawBytes.Length;
            string text = GBK.GetString(rawBytes);

            string slotAlloc =
                "if($FwCName==\"\"||$FwCName==\"FwC10\"){$FwCName=\"FwC01\";}" +
                "else if($FwCName==\"FwC01\"){$FwCName=\"FwC02\";}" +
                "else if($FwCName==\"FwC02\"){$FwCName=\"FwC03\";}" +
                "else if($FwCName==\"FwC03\"){$FwCName=\"FwC04\";}" +
                "else if($FwCName==\"FwC04\"){$FwCName=\"FwC05\";}" +
                "else if($FwCName==\"FwC05\"){$FwCName=\"FwC06\";}" +
                "else if($FwCName==\"FwC06\"){$FwCName=\"FwC07\";}" +
                "else if($FwCName==\"FwC07\"){$FwCName=\"FwC08\";}" +
                "else if($FwCName==\"FwC08\"){$FwCName=\"FwC09\";}" +
                "else if($FwCName==\"FwC09\"){$FwCName=\"FwC10\";}\r\n" +
                "if($FwCName01==\"\"){$FwCName01=$FwCName;}" +
                "else if($FwCName02==\"\"){$FwCName02=$FwCName;}" +
                "else if($FwCName03==\"\"){$FwCName03=$FwCName;}" +
                "else if($FwCName04==\"\"){$FwCName04=$FwCName;}" +
                "else if($FwCName05==\"\"){$FwCName05=$FwCName;}" +
                "else if($FwCName06==\"\"){$FwCName06=$FwCName;}" +
                "else if($FwCName07==\"\"){$FwCName07=$FwCName;}" +
                "else if($FwCName08==\"\"){$FwCName08=$FwCName;}" +
                "else if($FwCName09==\"\"){$FwCName09=$FwCName;}" +
                "else if($FwCName10==\"\"){$FwCName10=$FwCName;}";

            string setfwBody = "($画像,$回想判定)\r\n{\r\n" + slotAlloc + "\r\n" +
@"$ナット名=$FwCName;$FwH_text_Window=true;$FwH_text_Window_begin=true;$FwPri=20001;$FwPri02=20004;
CreateTexture($ナット名,$FwPri,116,578,$画像);Fade($ナット名,0,0,null,true);
Move($ナット名,0,@0,450,null,true);Request($ナット名,Hideable);SetAlias($ナット名,$ナット名);
if($回想判定==""normal""){}
else if($回想判定==""Sepia""||$回想判定==""sepia""){CreateColor(""Face_Sepia"",$FwPri02,116,450,122,122,#847000);Fade(""Face_Sepia"",0,0,null,true);Request(""Face_Sepia"",MulRender);Request(""Face_Sepia"",Hideable);SetAlias(""Face_Sepia"",""Face_Sepia"");$FaceWindow_Change=true;}
else if($回想判定==""monoc""||$回想判定==""Monoc""){SetTone($ナット名,Monochrome);$回想判定="""";}
}";

            string onfwBody = "($画像,$回想判定)\r\n{\r\n" + slotAlloc + "\r\n" +
@"$ナット名=$FwCName;$FwPri02=20004;
CreateTexture($ナット名,20001,116,578,$画像);Fade($ナット名,0,0,null,true);
SetAlias($ナット名,$ナット名);Request($ナット名,Hideable);Move($ナット名,0,@0,450,null,true);
if($回想判定==""normal""){}
else if($回想判定==""Sepia""||$回想判定==""sepia""){CreateColor(""Face_Sepia"",$FwPri02,116,450,122,122,#847000);Fade(""Face_Sepia"",0,0,null,true);Request(""Face_Sepia"",MulRender);Request(""Face_Sepia"",Hideable);SetAlias(""Face_Sepia"",""Face_Sepia"");$FaceWindow_Change=true;}
else if($回想判定==""monoc""||$回想判定==""Monoc""){SetTone($ナット名,Monochrome);$回想判定="""";}
}";

            string fwBody = "($画像,$回想判定)\r\n{\r\n" + slotAlloc + "\r\n" +
@"$ナット名=$FwCName;$FwPri02=20004;
CreateTexture($ナット名,20001,116,576,$画像);Fade($ナット名,0,0,null,true);
Move($ナット名,0,@0,450,null,true);Request($ナット名,Hideable);SetAlias($ナット名,$ナット名);
if($回想判定==""normal""){}
else if($回想判定==""Sepia""){if($FaceWindow_Change==true){}else{CreateColor(""Face_Sepia"",$FwPri02,116,450,122,122,#847000);Fade(""Face_Sepia"",0,0,null,true);Request(""Face_Sepia"",MulRender);Request(""Face_Sepia"",Hideable);SetAlias(""Face_Sepia"",""Face_Sepia"");$回想判定="""";}}
else if($回想判定==""sepia""){CreateColor(""Face_Sepia"",$FwPri02,116,450,122,122,#847000);Fade(""Face_Sepia"",0,0,null,true);Request(""Face_Sepia"",MulRender);Request(""Face_Sepia"",Hideable);SetAlias(""Face_Sepia"",""Face_Sepia"");$回想判定="""";}
else if($回想判定==""monoc""||$回想判定==""Monoc""){SetTone($ナット名,Monochrome);$回想判定="""";}
Fade(""@Face_Sepia"",0,300,null,false);FadeFwH(0,true);
}";

            string setnwBody = "($画像)\r\n{\r\n" + slotAlloc + "\r\n" +
@"$ナット名=$FwCName;$FwH_text_Window=true;$FwH_text_Window_begin=true;$FwPri=20001;
CreateTexture($ナット名,$FwPri,116,576,$画像);
Move($ナット名,0,@0,450,null,true);Fade($ナット名,0,0,null,true);
Request($ナット名,Hideable);SetAlias($ナット名,$ナット名);
}";

            string nwBody = "($画像)\r\n{\r\n" + slotAlloc + "\r\n" +
@"$ナット名=$FwCName;
CreateTexture($ナット名,20001,116,576,$画像);Fade($ナット名,0,0,null,true);
Move($ナット名,0,@0,450,null,true);Request($ナット名,Hideable);SetAlias($ナット名,$ナット名);
Fade(""@Face_Sepia"",0,0,null,false);FadeFwH(0,true);
}";

            string fadefwBody =
@"($描画時間,$待ち)
{
if($FwCName01!=""""){$ナット名=$FwCName01;$FwCName01="""";}
else if($FwCName02!=""""){$ナット名=$FwCName02;$FwCName02="""";}
else if($FwCName03!=""""){$ナット名=$FwCName03;$FwCName03="""";}
else if($FwCName04!=""""){$ナット名=$FwCName04;$FwCName04="""";}
else if($FwCName05!=""""){$ナット名=$FwCName05;$FwCName05="""";}
else if($FwCName06!=""""){$ナット名=$FwCName06;$FwCName06="""";}
else if($FwCName07!=""""){$ナット名=$FwCName07;$FwCName07="""";}
else if($FwCName08!=""""){$ナット名=$FwCName08;$FwCName08="""";}
else if($FwCName09!=""""){$ナット名=$FwCName09;$FwCName09="""";}
else if($FwCName10!=""""){$ナット名=$FwCName10;$FwCName10="""";}
$FwP=1;$Fw位置=""C"";PreFadeFw();
$FaceFwC2=$FaceFwC;$FaceFwC=$nut;$FwCP=1;$FwHP=1;
$nutFwC=$setnut;$nutFwC2=$astnut;$nutFwH=$setnut;$nutFwH2=$astnut;
}";

            string delfwBody =
@"($描画時間,$待ち)
{
$ナット名=""名無し"";$FwP=0;$Fw位置=""C"";$位置=""C"";
if($FwH_Back_Ex==true){Fade(""@backFwH"",$描画時間,0,null,false);$FwH_Back_Ex=false;Request(""@backFwH"",Disused);}
else if($FwC_Back_Ex==true){Fade(""@backFwC"",$描画時間,0,null,false);$FwC_Back_Ex=false;Request(""@backFwC"",Disused);}
PreFadeFw();
$FwH_text_Window=false;$FwC_text_Window=false;$FwL_text_Window=false;$FwR_text_Window=false;$FwCP=0;$FwHP=0;
}";

            text = ReplaceFunctionExact(text, "SetNwH",
@"function SetNwCH($画像)
{
if($FwCHName==""""||$FwCHName==""FwCH10""){$FwCHName=""FwCH01"";}else if($FwCHName==""FwCH01""){$FwCHName=""FwCH02"";}else if($FwCHName==""FwCH02""){$FwCHName=""FwCH03"";}else if($FwCHName==""FwCH03""){$FwCHName=""FwCH04"";}else if($FwCHName==""FwCH04""){$FwCHName=""FwCH05"";}else if($FwCHName==""FwCH05""){$FwCHName=""FwCH06"";}else if($FwCHName==""FwCH06""){$FwCHName=""FwCH07"";}else if($FwCHName==""FwCH07""){$FwCHName=""FwCH08"";}else if($FwCHName==""FwCH08""){$FwCHName=""FwCH09"";}else if($FwCHName==""FwCH09""){$FwCHName=""FwCH10"";}
if($FwCHName01==""""){$FwCHName01=$FwCHName;}else if($FwCHName02==""""){$FwCHName02=$FwCHName;}else if($FwCHName03==""""){$FwCHName03=$FwCHName;}else if($FwCHName04==""""){$FwCHName04=$FwCHName;}else if($FwCHName05==""""){$FwCHName05=$FwCHName;}else if($FwCHName06==""""){$FwCHName06=$FwCHName;}else if($FwCHName07==""""){$FwCHName07=$FwCHName;}else if($FwCHName08==""""){$FwCHName08=$FwCHName;}else if($FwCHName09==""""){$FwCHName09=$FwCHName;}else if($FwCHName10==""""){$FwCHName10=$FwCHName;}
$ナット名=$FwCHName;$FwCH_text_Window=true;$FwCH_text_Window_begin=true;$FwPri=20001;
CreateTexture($ナット名,$FwPri,228,576,$画像);Move($ナット名,0,@0,228,null,true);Fade($ナット名,0,0,null,true);Request($ナット名,Hideable);SetAlias($ナット名,$ナット名);
}", 2);

            foreach (string fn in new[] { "SetFwH", "SetFwC", "SetFwL", "SetFwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + setfwBody);
            text = ReplaceFunctionExact(text, "OnFwC", "function OnFwC" + onfwBody);
            foreach (string fn in new[] { "FwH", "FwC", "FwL", "FwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + fwBody);
            foreach (string fn in new[] { "SetNwH", "SetNwC", "SetNwL", "SetNwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + setnwBody);
            foreach (string fn in new[] { "NwH", "NwC", "NwL", "NwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + nwBody);
            foreach (string fn in new[] { "FadeFwH", "FadeFwC", "FadeFwL", "FadeFwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + fadefwBody);
            foreach (string fn in new[] { "DeleteFwH", "DeleteFwC", "DeleteFwL", "DeleteFwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + delfwBody);

            byte[] outBytes = GBK.GetBytes(text);
            if (outBytes.Length != origLen)
                throw new InvalidOperationException("function_stand.nss length changed: " + outBytes.Length + " != " + origLen);
            return outBytes;
        }

        public static byte[] WidenTexturePng(byte[] srcPng, int targetWidth, int leftKeep, int rightKeep, int sliceX)
        {
            using (var msIn = new MemoryStream(srcPng))
            using (var src = new Bitmap(msIn))
            using (var dst = new Bitmap(targetWidth, src.Height, PixelFormat.Format32bppArgb))
            {
                int w = src.Width, h = src.Height;
                int midEnd = targetWidth - rightKeep;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < leftKeep; x++)
                        dst.SetPixel(x, y, src.GetPixel(x, y));
                    Color col = src.GetPixel(sliceX, y);
                    for (int x = leftKeep; x < midEnd; x++)
                        dst.SetPixel(x, y, col);
                    for (int i = 0; i < rightKeep; i++)
                        dst.SetPixel(midEnd + i, y, src.GetPixel(w - rightKeep + i, y));
                }
                using (var msOut = new MemoryStream())
                {
                    dst.Save(msOut, ImageFormat.Png);
                    return msOut.ToArray();
                }
            }
        }

        public static void ApplyPatch(string gameDir, bool convertSaves, string customSaveRoot, Action<string> log)
        {
            string nssPath = Path.Combine(gameDir, "nss.npa");
            string cg2Path = Path.Combine(gameDir, "cg2.npa");
            string cgPath = Path.Combine(gameDir, "cg.npa");
            if (!File.Exists(nssPath) || !File.Exists(cg2Path) || !File.Exists(cgPath))
                throw new FileNotFoundException("该目录缺少游戏核心文件（nss.npa / cg2.npa / cg.npa），请确认选择了正确的游戏根目录。");

            string backupDir = Path.Combine(gameDir, "backup_vertical");
            string horizDir = Path.Combine(gameDir, "patch_horizontal");
            Directory.CreateDirectory(backupDir);
            Directory.CreateDirectory(horizDir);

            // 1. Pristine backup (never overwrite existing backup)
            string bakNss = Path.Combine(backupDir, "nss.npa");
            string bakCg2 = Path.Combine(backupDir, "cg2.npa");
            if (!File.Exists(bakNss)) { File.Copy(nssPath, bakNss); log("已备份原版 nss.npa -> backup_vertical\\nss.npa"); }
            if (!File.Exists(bakCg2)) { File.Copy(cg2Path, bakCg2); log("已备份原版 cg2.npa -> backup_vertical\\cg2.npa"); }

            // 2. Patch nss.npa from pristine backup
            log("正在解包并修补 nss.npa（等长原位替换）...");
            var nssArc = NpaArchive.ReadFull(bakNss);
            byte[] horizFn = null, horizStand = null;
            int patchedCnt = 0;
            foreach (var ent in nssArc.Entries)
            {
                if (ent.EntryType != 2) continue;
                string name = Encoding.ASCII.GetString(ent.NameBytes);
                if (name == "function.nss")
                {
                    ent.Content = PatchFunctionNss(ent.Content);
                    horizFn = ent.Content;
                    patchedCnt++;
                }
                else if (name == "function_stand.nss")
                {
                    ent.Content = PatchFunctionStandNss(ent.Content);
                    horizStand = ent.Content;
                    patchedCnt++;
                }
            }
            if (patchedCnt != 2)
                throw new InvalidOperationException("在 nss.npa 中未找到 function.nss 或 function_stand.nss。");

            nssArc.WriteFull(nssPath);
            File.Copy(nssPath, Path.Combine(horizDir, "nss.npa"), true);
            log("已生成横排 nss.npa。");

            // 3. Extract original THTextWindow textures from cg.npa & widen to 800x134
            log("正在从 cg.npa 提取文字栏底图并生成 800×134 宽版底图...");
            var extracted = NpaArchive.ExtractSelected(cgPath, new[] {
                @"sys\adv\thtextwindow.png",
                @"sys\adv\thtextwindow_fw.png"
            });
            if (!extracted.ContainsKey(@"sys\adv\thtextwindow.png") || !extracted.ContainsKey(@"sys\adv\thtextwindow_fw.png"))
                throw new InvalidOperationException("未能从 cg.npa 提取 sys\\adv\\thtextwindow.png 或 thtextwindow_fw.png。");

            byte[] widePlain = WidenTexturePng(extracted[@"sys\adv\thtextwindow.png"], 800, 20, 20, 100);
            byte[] wideFw = WidenTexturePng(extracted[@"sys\adv\thtextwindow_fw.png"], 800, 220, 20, 400);

            // 4. Patch cg2.npa from pristine backup (insert sys\adv + wide textures in sorted position & recompute 1-based eids)
            log("正在写入宽版文字栏贴图到 cg2.npa...");
            var cg2Arc = NpaArchive.ReadFull(bakCg2);
            var newEntries = new List<NpaEntry>();
            bool inserted = false;
            foreach (var ent in cg2Arc.Entries)
            {
                string low = Encoding.ASCII.GetString(ent.NameBytes).ToLowerInvariant();
                if (low == @"sys\adv" || low == @"sys\adv\thtextwindow_wide.png" || low == @"sys\adv\thtextwindow_fw_wide.png")
                    continue;
                newEntries.Add(ent);
                if (ent.EntryType == 1 && low == "sys" && !inserted)
                {
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv"), EntryType = 1, EntryId = 0, Content = null });
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv\thtextwindow_fw_wide.png"), EntryType = 2, EntryId = 0, Content = wideFw });
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv\thtextwindow_wide.png"), EntryType = 2, EntryId = 0, Content = widePlain });
                    inserted = true;
                }
            }
            if (!inserted) throw new InvalidOperationException("在 cg2.npa 中未找到 sys 目录节点。");

            var dirMap = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
            uint dirIdx = 0;
            foreach (var ent in newEntries)
            {
                string name = Encoding.ASCII.GetString(ent.NameBytes);
                if (ent.EntryType == 1)
                {
                    dirIdx++;
                    dirMap[name] = dirIdx;
                    ent.EntryId = 0;
                }
                else
                {
                    int sep = name.LastIndexOf('\\');
                    string parent = (sep > 0) ? name.Substring(0, sep) : "";
                    uint pid;
                    ent.EntryId = dirMap.TryGetValue(parent, out pid) ? pid : 0;
                }
            }
            cg2Arc.Entries = newEntries;
            cg2Arc.WriteFull(cg2Path);
            File.Copy(cg2Path, Path.Combine(horizDir, "cg2.npa"), true);
            log("已生成横排 cg2.npa。");

            // 5. Optionally convert all existing saves
            if (convertSaves)
            {
                int n = ConvertAllSaves(gameDir, horizFn, horizStand, customSaveRoot, log, true);
                log("已同步转换 " + n + " 个存档为横排格式。");
            }
        }

        public static void RestoreVertical(string gameDir, bool convertSaves, string customSaveRoot, Action<string> log)
        {
            string backupDir = Path.Combine(gameDir, "backup_vertical");
            string bakNss = Path.Combine(backupDir, "nss.npa");
            string bakCg2 = Path.Combine(backupDir, "cg2.npa");
            if (!File.Exists(bakNss) || !File.Exists(bakCg2))
                throw new FileNotFoundException("未找到 backup_vertical 备份文件，无法还原（可能尚未打过补丁）。");

            File.Copy(bakNss, Path.Combine(gameDir, "nss.npa"), true);
            File.Copy(bakCg2, Path.Combine(gameDir, "cg2.npa"), true);
            log("已还原原版竖排 nss.npa 与 cg2.npa。");

            if (convertSaves)
            {
                var origArc = NpaArchive.ReadFull(bakNss);
                byte[] origFn = null, origStand = null;
                foreach (var ent in origArc.Entries)
                {
                    if (ent.EntryType != 2) continue;
                    string name = Encoding.ASCII.GetString(ent.NameBytes);
                    if (name == "function.nss") origFn = ent.Content;
                    else if (name == "function_stand.nss") origStand = ent.Content;
                }
                if (origFn != null && origStand != null)
                {
                    int n = ConvertAllSaves(gameDir, origFn, origStand, customSaveRoot, log);
                    log("已同步转换 " + n + " 个存档为原版竖排格式。");
                }
            }
        }

        public static List<string> FindAllSaveSlotDirs(string customSaveRoot = null)
        {
            var slots = new List<string>();
            if (!string.IsNullOrEmpty(customSaveRoot))
            {
                ScanSaveRoot(customSaveRoot, slots);
                return slots;
            }
            string nitroRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Nitroplus");
            if (!Directory.Exists(nitroRoot)) return slots;

            // Support both Chinese ("装甲恶鬼村正") and Japanese ("装甲悪鬼村正") save folders
            foreach (var gameFolder in Directory.GetDirectories(nitroRoot))
            {
                string gName = Path.GetFileName(gameFolder);
                if (!gName.Contains("村正") || gName.Contains("邪念") || gName.Contains("_RouteMap")) continue;
                ScanSaveRoot(gameFolder, slots);
            }
            return slots;
        }

        private static void ScanSaveRoot(string root, List<string> slots)
        {
            if (!Directory.Exists(root)) return;
            if (File.Exists(Path.Combine(root, "script.npf")))
            {
                slots.Add(root);
                return;
            }
            foreach (var sub in Directory.GetDirectories(root))
            {
                if (File.Exists(Path.Combine(sub, "script.npf")))
                    slots.Add(sub);
                else
                {
                    foreach (var sub2 in Directory.GetDirectories(sub))
                    {
                        if (File.Exists(Path.Combine(sub2, "script.npf")))
                            slots.Add(sub2);
                    }
                }
            }
        }

        private static byte[] DecryptNpf(string path, out byte outKey)
        {
            byte[] d = File.ReadAllBytes(path);
            if (d.Length < 20 || d[0] != 'N' || d[1] != 'P' || d[2] != 'S' || d[3] != 'F')
                throw new InvalidDataException("Not an NPSF file: " + path);
            int usize = BitConverter.ToInt32(d, 4);
            byte[] payload = new byte[d.Length - 16];
            Buffer.BlockCopy(d, 16, payload, 0, payload.Length);

            for (int k = 0; k < 256; k++)
            {
                byte b0 = (byte)((CryptoZlib.MURAMASA_TABLE[payload[0]] - k) & 0xFF);
                byte b1 = (byte)((CryptoZlib.MURAMASA_TABLE[payload[1]] - k) & 0xFF);
                if (b0 == 0x78 && (b1 == 0x01 || b1 == 0x5E || b1 == 0x9C || b1 == 0xDA))
                {
                    byte[] test = (byte[])payload.Clone();
                    int lim = Math.Min(test.Length, 0x1000);
                    for (int j = 0; j < lim; j++)
                        test[j] = (byte)((CryptoZlib.MURAMASA_TABLE[test[j]] - k) & 0xFF);
                    try
                    {
                        byte[] res = CryptoZlib.ZlibDecompress(test, usize);
                        outKey = (byte)k;
                        return res;
                    }
                    catch { }
                }
            }
            throw new InvalidDataException("Failed to decrypt NPSF: " + path);
        }

        private static void EncryptNpf(string path, byte key, byte[] raw)
        {
            byte[] comp = CryptoZlib.ZlibCompress(raw);
            int lim = Math.Min(comp.Length, 0x1000);
            for (int j = 0; j < lim; j++)
                comp[j] = CryptoZlib.INV_TABLE[(comp[j] + key) & 0xFF];

            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(Encoding.ASCII.GetBytes("NPSF"));
                bw.Write(raw.Length);
                bw.Write(1);
                bw.Write(1);
                bw.Write(comp);
            }
            File.Replace(tmp, path, null);
        }

        private static int IndexOfBytes(byte[] haystack, byte[] needle, int start)
        {
            int limit = haystack.Length - needle.Length;
            for (int i = start; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
        }

        private static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        }

        // A saved frame is independent of the embedded scripts. In mixed saves
        // the old root textures may still be visible behind the new wide box.
        private static bool HideLegacyBoxes(byte[] frames)
        {
            const int stride = 0x7800;
            if (frames.Length < 16 || Encoding.ASCII.GetString(frames, 0, 4) != "NPSF" ||
                BitConverter.ToInt32(frames, 8) != frames.Length ||
                16L + stride * (long)BitConverter.ToInt32(frames, 12) != frames.Length)
                return false;

            bool wide = false;
            var changes = new List<int>();
            for (int p = 28; p < frames.Length; p += stride)
            {
                int end = Array.IndexOf(frames, (byte)0, p, 128);
                if (end < 0) continue;
                string cmd = Encoding.ASCII.GetString(frames, p, end - p);
                if (cmd == "CreateTexture(\"boxH\",20000,112,InBottom,\"cg2/sys/adv/thtextwindow_wide.png\");" ||
                    cmd == "CreateTexture(\"boxTH\",20000,112,InBottom,\"cg2/sys/adv/thtextwindow_fw_wide.png\");")
                    wide = true;

                // Only the original five-character root aliases have this layout.
                string name = Encoding.ASCII.GetString(frames, end + 8, 5);
                if (name != "boxCC" && name != "boxCT" && name != "boxRR" &&
                    name != "boxRT" && name != "boxLL" && name != "boxLT") continue;
                bool face = name[4] == 'T';
                string expected = "CreateTexture(\"" + name + "\",20000,Center," +
                    (face ? "0" : "40") + ",\"cg/sys/adv/TextWindow" + (face ? "_Fw" : "") + ".png\");";
                int id = BitConverter.ToInt32(frames, p - 8);
                if (cmd != expected || id == 0 || frames[end + 13] != 0 ||
                    Encoding.ASCII.GetString(frames, end + 21, 6) != name + "\0" ||
                    BitConverter.ToInt32(frames, end + 30) != id ||
                    BitConverter.ToInt32(frames, end + 66) != 20000 ||
                    BitConverter.ToInt32(frames, end + 122) != id ||
                    BitConverter.ToInt32(frames, end + 134) != (face ? 0 : 40)) continue;
                if (frames[end + 138] != 0) changes.Add(end + 138);
            }
            if (!wide || changes.Count == 0) return false;
            foreach (int offset in changes) frames[offset] = 0;
            return true;
        }

        private static void ConvertFrames(string slot, string backup, bool horizontal, Action<string> log)
        {
            string path = Path.Combine(slot, "frames.npf");
            if (!File.Exists(path)) return;
            byte key;
            byte[] raw = DecryptNpf(path, out key);
            if (horizontal && !HideLegacyBoxes(raw)) return;

            // Match the entire repaired payload. Never roll back a newer save.
            string digest;
            using (var sha = SHA256.Create())
                digest = BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "");
            string original = Path.Combine(backup, "frames-" + digest + ".npf");
            if (horizontal)
            {
                if (!File.Exists(original)) File.Copy(path, original);
                EncryptNpf(path, key, raw);
                log("已隐藏存档 " + Path.GetFileName(slot) + " 中残留的竖排框。");
            }
            else if (File.Exists(original))
            {
                byte oldKey;
                byte[] check = DecryptNpf(original, out oldKey);
                if (!HideLegacyBoxes(check) || !System.Linq.Enumerable.SequenceEqual(check, raw))
                    throw new InvalidDataException("存档画面备份校验失败：" + original);
                File.Copy(original, path + ".tmp", true);
                File.Replace(path + ".tmp", path, null);
            }
        }

        public static int ConvertAllSaves(string gameDir, byte[] fnBytes, byte[] standBytes, string customSaveRoot, Action<string> log, bool horizontal = false)
        {
            var slots = FindAllSaveSlotDirs(customSaveRoot);
            if (slots.Count == 0) return 0;

            string saveBackupBase = Path.Combine(gameDir, "backup_vertical", "saves");
            Directory.CreateDirectory(saveBackupBase);

            var targets = new[] {
                new KeyValuePair<byte[], byte[]>(Encoding.ASCII.GetBytes("nss\\function.nss\0\0\0\0"), fnBytes),
                new KeyValuePair<byte[], byte[]>(Encoding.ASCII.GetBytes("nss\\function_stand.nss\0\0\0\0"), standBytes)
            };

            int converted = 0;
            foreach (var slotDir in slots)
            {
                string slotName = Path.GetFileName(slotDir);
                string bakSlot = Path.Combine(saveBackupBase, slotName);
                if (!Directory.Exists(bakSlot))
                    CopyDir(slotDir, bakSlot);

                string sp = Path.Combine(slotDir, "script.npf");
                byte key;
                byte[] sdata = DecryptNpf(sp, out key);
                if (sdata.Length < 16 || sdata[0] != 'N' || sdata[1] != 'P' || sdata[2] != 'S' || sdata[3] != 'S')
                    continue;

                int rep = 0;
                foreach (var kv in targets)
                {
                    int pos = 0;
                    while (true)
                    {
                        int idx = IndexOfBytes(sdata, kv.Key, pos);
                        if (idx < 0) break;
                        int lenOff = idx + kv.Key.Length;
                        int oldLen = BitConverter.ToInt32(sdata, lenOff);
                        int contentStart = lenOff + 4;
                        if (oldLen != kv.Value.Length)
                            throw new InvalidOperationException("存档 " + slotName + " 内嵌脚本长度不匹配（" + oldLen + " != " + kv.Value.Length + "）");
                        Buffer.BlockCopy(kv.Value, 0, sdata, contentStart, kv.Value.Length);
                        rep++;
                        pos = contentStart + kv.Value.Length;
                    }
                }
                if (rep > 0)
                {
                    EncryptNpf(sp, key, sdata);
                    ConvertFrames(slotDir, bakSlot, horizontal, log);
                    converted++;
                }
            }
            return converted;
        }
    }

    class MainForm : Form
    {
        private readonly ComboBox _edition = new ComboBox();
        private readonly Label _detected = new Label();
        private TextBox _txtGameDir;
        private Label _lblStatus;
        private Label _lblSaves;
        private CheckBox _chkSaves, _chkScaling;
        private Button _btnApply;
        private Button _btnRestore;
        private Button _btnLaunch;
        private TextBox _txtLog;

        private float _scale = 1.0f;
        private int S(int v) { return (int)Math.Round(v * _scale); }

        public MainForm()
        {
            InitUi();
            AutoDetectGameDir();
            RefreshStatus();
        }

        private Rectangle Box(int x,int y,int w,int h)
        {
            return new Rectangle(S(x),S(y),S(w),S(h));
        }

        private static Color Ink(string hex) { return ColorTranslator.FromHtml("#"+hex); }

        private void PaintSkin()
        {
            var canvas = new Bitmap(ClientSize.Width, ClientSize.Height);
            using (var g = Graphics.FromImage(canvas))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.Clear(Ink("F5EBD6"));
                var asm = typeof(MainForm).Assembly;
                using (var paper = asm.GetManifestResourceStream("Paper.png"))
                if (paper != null)
                using (var image = Image.FromStream(paper))
                    g.DrawImage(image, Box(0,140,600,488), 0,0,815,576, GraphicsUnit.Pixel);
                using (var shade = new SolidBrush(Color.FromArgb(67,221,195,148)))
                    g.FillRectangle(shade,Box(0,140,600,488));
                using (var red = new SolidBrush(Ink("721C19"))) g.FillRectangle(red,Box(0,0,600,140));
                using (var mountain = asm.GetManifestResourceStream("Mountain.png"))
                if (mountain != null)
                using (var image = Image.FromStream(mountain))
                    g.DrawImage(image,Box(0,0,600,140),0,35,1024,239,GraphicsUnit.Pixel);
                using (var dark = new System.Drawing.Drawing2D.LinearGradientBrush(Box(0,0,600,140),
                    Color.FromArgb(235,19,10,9),Color.FromArgb(20,25,5,6),0f))
                    g.FillRectangle(dark,Box(0,0,600,140));
                using (var strip = new System.Drawing.Drawing2D.LinearGradientBrush(Box(37,0,86,137),
                    Ink("F7D792"), Ink("C88940"), 90f))
                    g.FillRectangle(strip,Box(37,0,86,137));
                using (var logo = asm.GetManifestResourceStream("Title.png"))
                if (logo != null)
                using (var image = Image.FromStream(logo))
                    g.DrawImage(image,Box(41,10,78,116));
                else
                using (var brush = new SolidBrush(Ink("381B12")))
                using (var font = new Font("SimSun", 28, FontStyle.Bold))
                using (var format = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
                    g.DrawString("村\n正",font,brush,Box(37,0,86,137),format);
                using (var gold = new SolidBrush(Ink("BD9151")))
                {
                    g.FillRectangle(gold,Box(0,137,600,3));
                    g.FillRectangle(gold,Box(135,28,1,82));
                    g.FillRectangle(gold,Box(55,399,490,1));
                }
            }
            BackgroundImage = canvas;
            BackgroundImageLayout = ImageLayout.None;
            Disposed += (s,e) => canvas.Dispose();
        }

        private Label Caption(string text,Rectangle bounds,string color,float size,bool bold)
        {
            var label = new Label { Text=text, Bounds=bounds, BackColor=Color.Transparent,
                ForeColor=Ink(color), TextAlign=ContentAlignment.MiddleLeft,
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular) };
            Controls.Add(label);
            return label;
        }

        private Button ActionButton(string text,Rectangle bounds,string fill,string color,string hover)
        {
            var button = new Button { Text=text,Bounds=bounds,BackColor=Ink(fill),ForeColor=Ink(color),
                Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand };
            button.FlatAppearance.BorderColor=Ink("AB844F");
            button.FlatAppearance.MouseOverBackColor=Ink(hover);
            button.FlatAppearance.MouseDownBackColor=Ink("B28955");
            button.EnabledChanged += (s,e) => button.BackColor=Ink(button.Enabled?fill:"E3D9C6");
            Controls.Add(button);
            return button;
        }

        private void InitUi()
        {
            using (var g = CreateGraphics()) _scale = g.DpiX / 96f;
            string version = typeof(MainForm).Assembly.GetName().Version.ToString(3);
            Text = "装甲恶鬼村正 · 横排补丁工具 v" + version;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            ForeColor = Ink("392C23");
            ClientSize = new Size(S(600), S(628));
            PaintSkin();
            using (var icon = typeof(MainForm).Assembly.GetManifestResourceStream("Chacha.ico"))
            if (icon != null) Icon = new Icon(icon, S(32), S(32));

            Caption("装甲恶鬼村正   /   本篇 · 邪念篇",Box(158,24,392,24),"F1CC89",9,true);
            var title=Caption("底部横排文字栏",Box(155,47,396,48),"FFF3D8",22,true);
            title.Font = new Font("SimSun",23,FontStyle.Bold);
            Caption("补丁工具     VER. " + version,Box(159,94,330,20),"EACB99",8.5f,false);

            Caption("游戏目录",Box(54,156,85,27),"64211C",10,true);
            _txtGameDir = new TextBox { Bounds=Box(139,158,324,26), Font=Font,
                BorderStyle=BorderStyle.FixedSingle, BackColor=Ink("FFFCF4"), ForeColor=ForeColor };
            Controls.Add(_txtGameDir);
            ActionButton("浏览…",Box(473,154,73,31),"382822","FFEAC4","624333").Click += (s,e) => BrowseFolder();
            Caption("游戏版本",Box(54,197,85,27),"64211C",10,true);
            _edition.DropDownStyle = ComboBoxStyle.DropDownList;
            _edition.Items.AddRange(new object[] { "自动检测", "本篇", "邪念篇（FD）" });
            _edition.Bounds=Box(139,198,132,27);
            _edition.SelectedIndex=0;
            Controls.Add(_edition);
            _detected.Bounds=Box(281,192,266,38);
            _detected.Font=new Font("Microsoft YaHei UI",9f);
            _detected.TextAlign=ContentAlignment.MiddleLeft;
            _detected.BackColor=Color.Transparent;
            Controls.Add(_detected);

            var panel = new Panel { Bounds=Box(54,238,492,62), BackColor=Ink("EEE1C7") };
            panel.Controls.Add(new Panel { Dock=DockStyle.Left, Width=S(4), BackColor=Ink("962F20") });
            _lblStatus=new Label { Bounds=Box(16,6,471,26),TextAlign=ContentAlignment.MiddleLeft,
                Font=new Font("Microsoft YaHei UI",9.5f,FontStyle.Bold),ForeColor=Ink("6B2D20") };
            _lblSaves=new Label { Bounds=Box(16,32,471,23),TextAlign=ContentAlignment.MiddleLeft,
                Font=new Font("Microsoft YaHei UI",9f),ForeColor=Ink("65513C") };
            panel.Controls.AddRange(new Control[]{_lblStatus,_lblSaves});
            Controls.Add(panel);
            _chkSaves=new CheckBox { Bounds=Box(56,310,490,27),BackColor=Color.Transparent,Checked=true,
                Text="同时转换已有存档，自动备份原存档" };
            _chkScaling=new CheckBox { Bounds=Box(56,339,490,27),BackColor=Color.Transparent,
                Text="启用 16:9 窗口缩放（仅本篇，支持拖动边框和最大化）" };
            Controls.AddRange(new Control[]{_chkSaves,_chkScaling});
            Caption("勾选后应用可升级旧插件。若画面闪烁，取消勾选后重新应用即可停用。",
                Box(74,366,474,24),"78543A",8.5f,false);
            _btnApply=ActionButton("应用横排  ·  左侧角色表情",Box(54,414,492,46),"8F201C","FFF1CF","AE3023");
            _btnApply.Font=new Font("Microsoft YaHei UI",12f,FontStyle.Bold);
            _btnApply.Click += (s,e) => RunPatch(true);
            _btnRestore=ActionButton("还原原版竖排",Box(54,470,240,38),"F4E6CC","583B27","EBD6AF");
            _btnRestore.Click += (s,e) => RunPatch(false);
            _btnLaunch=ActionButton("启动游戏",Box(306,470,240,38),"352522","F5DCA6","594035");
            _btnLaunch.Click += (s,e) => LaunchGame();
            Caption("操作记录",Box(54,518,492,24),"694C34",9,true);
            _txtLog = new TextBox { Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,
                BorderStyle=BorderStyle.None, BackColor=Ink("302622"),ForeColor=Ink("F2DEB7"),
                Font=new Font("Microsoft YaHei UI",9f), Bounds=Box(54,546,492,62),
                Text=" 等待操作。请先保存进度并退出游戏。" };
            Controls.Add(_txtLog);
            _txtGameDir.TextChanged += (s,e) => RefreshStatus();
            _edition.SelectedIndexChanged += (s,e) => RefreshStatus();
        }
        private void AutoDetectGameDir()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (Game.HasCore(exeDir))
            {
                _txtGameDir.Text = exeDir;
                return;
            }
            string cwd = Environment.CurrentDirectory.TrimEnd('\\');
            if (Game.HasCore(cwd))
            {
                _txtGameDir.Text = cwd;
                return;
            }
            _txtGameDir.Text = "";
        }

        private Edition Selected(string dir)
        {
            string message;
            var target = Game.Resolve(dir, (Edition)_edition.SelectedIndex, out message);
            _detected.Text = target == Edition.Auto ? message : "已选择  ·  " + message;
            return target;
        }
        private void BrowseFolder()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "请选择《装甲恶鬼村正》游戏根目录（含 nss.npa、cg.npa）";
                if (Directory.Exists(_txtGameDir.Text))
                    dlg.SelectedPath = _txtGameDir.Text;
                if (dlg.ShowDialog() == DialogResult.OK)
                    _txtGameDir.Text = dlg.SelectedPath;
            }
        }

        private static string FileHash(string path)
        {
            if (!File.Exists(path)) return "";
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs));
        }

        private void RefreshStatus()
        {
            string dir = _txtGameDir.Text.Trim();
            var target = Selected(dir);
            _btnApply.Enabled = _btnRestore.Enabled = _btnLaunch.Enabled = target != Edition.Auto;
            _chkScaling.Enabled = target == Edition.Main;
            if (!_chkScaling.Enabled) _chkScaling.Checked = false;
            if (target == Edition.Auto)
            {
                _lblStatus.ForeColor = Ink("6B2D20"); _lblStatus.Text = "确定游戏版本后即可应用或还原补丁。";
                _lblSaves.Text = "请选择包含游戏程序和资源包的根目录。";
                return;
            }
            else
            {
                string curHash = FileHash(Path.Combine(dir, "nss.npa"));
                string hHash = FileHash(Path.Combine(dir, "patch_horizontal", "nss.npa"));
                string vHash = FileHash(Path.Combine(dir, "backup_vertical", "nss.npa"));
                if (target == Edition.Main && WindowScaling.NeedsUpgrade(dir))
                {
                    _lblStatus.Text = "检测到旧版缩放插件。勾选缩放后应用可升级，不勾选则停用。";
                    _lblStatus.ForeColor = Color.FromArgb(160, 75, 10);
                }
                else if (curHash != "" && curHash == hHash)
                {
                    _lblStatus.Text = "当前状态：已安装 底部横排文字栏补丁（含左侧表情）";
                    _lblStatus.ForeColor = Ink("3C602E");
                }
                else if (vHash == "" || curHash == vHash)
                {
                    _lblStatus.Text = "当前状态：原版竖排文字栏";
                    _lblStatus.ForeColor = Ink("67412B");
                }
                else
                {
                    _lblStatus.Text = "当前状态：已检测到游戏目录（可点击应用补丁）";
                    _lblStatus.ForeColor = Ink("67412B");
                }
            }

            var saves = target == Edition.FD ? MuramasaJanenHorizontalPatch.PatchEngine.FindAllSaveSlotDirs() : PatchEngine.FindAllSaveSlotDirs();
            _lblSaves.Text = saves.Count > 0
                ? string.Format("存档检测：在 AppData 中检测到 {0} 个存档，可一键同步转换", saves.Count)
                : "存档检测：暂未检测到已有存档（新开游戏直接生效）";
        }


        private void AppendLog(string msg)
        {
            _txtLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + "\r\n");
            Application.DoEvents();
        }

        private void RunPatch(bool toHorizontal)
        {
            string dir = _txtGameDir.Text.Trim();
            var target = Selected(dir);
            if (target == Edition.Auto) { RefreshStatus(); return; }
            bool scaling = toHorizontal && _chkScaling.Checked;
            Enabled = false;
            _txtLog.Clear();
            try
            {
                UseWaitCursor = true;
                string result;
                int code = Game.Run(target, dir, toHorizontal, _chkSaves.Checked, null, scaling, AppendLog, out result);
                AppendLog(result);
                RefreshStatus();
                string layout = toHorizontal ? "已应用底部横排，原始封包备份在 backup_vertical。" : "已还原原版竖排。";
                MessageBox.Show(layout + "\n" + result, "操作结果", MessageBoxButtons.OK,
                    code == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                AppendLog("错误：" + ex.Message);
                MessageBox.Show("操作失败：\n" + ex.Message,
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                Enabled = true;
                RefreshStatus();
            }
        }
        private void LaunchGame()
        {
            string dir = _txtGameDir.Text.Trim();
            var target = Selected(dir);
            if (target == Edition.Auto) { RefreshStatus(); return; }
            var names = Game.Names(target);
            string exe = Path.Combine(dir, names[0] + ".exe");
            if (!File.Exists(exe)) exe = Path.Combine(dir, names[1] + ".exe");
            if (!File.Exists(exe))
            {
                MessageBox.Show("未找到 " + string.Join(".exe 或 ", names) + ".exe。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (Game.Running(target))
            {
                MessageBox.Show("游戏已经在运行中。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Process.Start(new ProcessStartInfo {
                FileName = exe,
                WorkingDirectory = dir,
                UseShellExecute = true
            });
            Close();
        }
    }

    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            // CLI mode for automation/testing:
            //   --apply <gameDir> [--scaling | --no-scaling] [--no-saves] [--save-root <dir>]
            //   --restore <gameDir> [--no-saves] [--save-root <dir>]
            if (args.Length >= 2 && (args[0] == "--apply" || args[0] == "--restore"))
            {
                string gameDir = args[1];
                bool convSaves = true, scaling = false;
                Edition choice = Edition.Auto; string saveRoot = null;
                for (int i = 2; i < args.Length; i++)
                {
                    if (args[i] == "--game")
                    {
                        if (++i >= args.Length) return 1;
                        switch (args[i]) {
                            case "auto": choice = Edition.Auto; break;
                            case "main": choice = Edition.Main; break;
                            case "fd": choice = Edition.FD; break;
                            default: return 1;
                        }
                    }
                    else if (args[i] == "--scaling") scaling = args[0] == "--apply";
                    else if (args[i] == "--no-scaling") scaling = false;
                    else if (args[i] == "--no-saves") convSaves = false;
                    else if (args[i] == "--save-root" && i + 1 < args.Length) saveRoot = args[++i]; else return 1;
                }
                try
                {
                    string result;
                    var target = Game.Resolve(gameDir, choice, out result);
                    if (target == Edition.Auto) throw new InvalidOperationException(result);
                    int code = Game.Run(target, gameDir, args[0] == "--apply", convSaves, saveRoot, scaling, Console.WriteLine, out result);
                    Console.WriteLine(result);
                    return code;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("ERROR: " + ex);
                    return 1;
                }
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}

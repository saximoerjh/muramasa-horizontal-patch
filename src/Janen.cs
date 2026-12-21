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



namespace MuramasaJanenHorizontalPatch
{
    static class CryptoZlib
    {
        // Extracted from MuramasaAD_cn.exe (offset 0x1AA878, inverse permutation)
        public static readonly byte[] JANEN_TABLE = new byte[] {
            0xA1, 0xF1, 0x70, 0x5F, 0x5D, 0x01, 0xFA, 0xF6, 0x80, 0xCD, 0xAF, 0xEE, 0x37, 0x1A, 0x6A, 0xC0,
            0xF9, 0x87, 0xD4, 0xBE, 0xC5, 0xB3, 0x63, 0x06, 0x67, 0x1F, 0xD5, 0x4F, 0x27, 0x4E, 0xB7, 0xBF,
            0x92, 0xAE, 0x9E, 0xD7, 0x56, 0x54, 0x39, 0x69, 0x24, 0x84, 0x10, 0x3B, 0xDF, 0xA0, 0xB4, 0x0F,
            0xC6, 0x4A, 0xC3, 0xB0, 0xF8, 0x7F, 0xCA, 0x90, 0xF3, 0xB5, 0x47, 0x07, 0xEC, 0x18, 0x2F, 0xCC,
            0xFD, 0x61, 0x7C, 0xFE, 0xE7, 0x77, 0x4C, 0x8F, 0xB9, 0x64, 0x05, 0x43, 0xC2, 0x7B, 0x32, 0x78,
            0xD8, 0x8A, 0x33, 0x95, 0xFC, 0x1D, 0xD1, 0x13, 0x04, 0x3A, 0x81, 0x6E, 0xF2, 0x97, 0x4D, 0x3C,
            0x16, 0xD9, 0x99, 0xC8, 0x86, 0x2B, 0x25, 0xD6, 0x5E, 0x8C, 0x02, 0x9B, 0x22, 0xE9, 0xAA, 0x00,
            0xE4, 0x44, 0xFF, 0x8B, 0x79, 0x9D, 0x75, 0x83, 0x94, 0x73, 0xC7, 0x3D, 0x34, 0x23, 0xE2, 0x6D,
            0x03, 0x31, 0x36, 0xCE, 0x2C, 0x7E, 0x1C, 0x9F, 0xC1, 0x50, 0xA7, 0xDB, 0x40, 0x3F, 0x0C, 0x6F,
            0xEB, 0xE3, 0x46, 0x4B, 0x8E, 0xD2, 0xA8, 0x76, 0xC9, 0xAC, 0x9A, 0x28, 0x9C, 0xA2, 0x8D, 0x59,
            0x52, 0x0A, 0xA6, 0x6B, 0x71, 0x7D, 0x48, 0x68, 0xE5, 0x7A, 0x65, 0x93, 0x91, 0x98, 0xBC, 0x26,
            0x82, 0x08, 0x66, 0xED, 0xCB, 0x42, 0xEA, 0x19, 0x60, 0xD0, 0xC4, 0xA9, 0xF4, 0x58, 0x55, 0x09,
            0x2A, 0x21, 0x5C, 0xE1, 0xE8, 0x2D, 0x17, 0x0B, 0x96, 0x62, 0xBA, 0x12, 0xDA, 0xBD, 0xAD, 0x30,
            0xA3, 0xE0, 0x74, 0x5A, 0x0E, 0x15, 0x45, 0x14, 0x6C, 0x85, 0xDD, 0xB2, 0xD3, 0xB8, 0xBB, 0xE6,
            0x2E, 0x29, 0xEF, 0xF5, 0xB1, 0xDE, 0x49, 0xFB, 0x3E, 0x41, 0x20, 0x88, 0x51, 0x1B, 0x89, 0xDC,
            0xAB, 0x57, 0x11, 0x53, 0xF0, 0xB6, 0xA4, 0x72, 0x35, 0x38, 0xF7, 0x0D, 0x5B, 0xCF, 0xA5, 0x1E
        };

        public static readonly byte[] INV_TABLE = new byte[256];

        static CryptoZlib()
        {
            for (int i = 0; i < 256; i++)
                INV_TABLE[JANEN_TABLE[i]] = (byte)i;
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
                            raw[j] = (byte)((CryptoZlib.JANEN_TABLE[raw[j]] - fk - j) & 0xFF);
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
                            raw[j] = (byte)((CryptoZlib.JANEN_TABLE[raw[j]] - fk - j) & 0xFF);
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
        // ISO-8859-1 is a lossless 1:1 byte-to-char mapping so mixed Shift-JIS + GBK scripts are never corrupted.
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);
        private static readonly Encoding SJIS = Encoding.GetEncoding(932);
        private static readonly Encoding GBK = Encoding.GetEncoding(936);

        // Encodes UTF-16 script snippet into Latin1-wrapped raw bytes:
        // "黑体" uses GBK (BA DA CC E5) to match MuramasaAD_cn.exe's font patch;
        // all Japanese variable names ($構文名, $画像, $回想判定, $ナット名, etc.) use Shift-JIS (CP932).
        private static string EncodeMixedToLatin1(string utf16)
        {
            const string fontToken = "黑体";
            byte[] gbkFont = GBK.GetBytes(fontToken);
            using (var ms = new MemoryStream())
            {
                int pos = 0;
                while (pos < utf16.Length)
                {
                    int idx = utf16.IndexOf(fontToken, pos, StringComparison.Ordinal);
                    if (idx < 0)
                    {
                        byte[] tail = SJIS.GetBytes(utf16.Substring(pos));
                        ms.Write(tail, 0, tail.Length);
                        break;
                    }
                    if (idx > pos)
                    {
                        byte[] part = SJIS.GetBytes(utf16.Substring(pos, idx - pos));
                        ms.Write(part, 0, part.Length);
                    }
                    ms.Write(gbkFont, 0, gbkFont.Length);
                    pos = idx + fontToken.Length;
                }
                return Latin1.GetString(ms.ToArray());
            }
        }

        private static string ReplaceFunctionExact(string latin1Text, string funcName, string newFuncCodeUtf16, int occurrence = 1)
        {
            return ReplaceFunctionExactRaw(latin1Text, funcName, EncodeMixedToLatin1(newFuncCodeUtf16), occurrence);
        }

        private static string ReplaceFunctionExactRaw(string latin1Text, string funcName, string newFuncLatin1, int occurrence = 1)
        {
            var lines = SplitLinesKeepEnds(latin1Text);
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
                        int origBlen = sbOrig.Length; // 1 Latin1 char == 1 byte

                        string norm = newFuncLatin1.Trim('\r', '\n').Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n") + "\r\n";
                        int newBlen = norm.Length;
                        if (newBlen > origBlen)
                            throw new InvalidOperationException(string.Format(
                                "Function {0} (occ={1}) grew too big: new={2} > orig={3}", funcName, occurrence, newBlen, origBlen));

                        int pad = origBlen - newBlen;
                        // Place padding spaces INSIDE the function body (just before the final '}')
                        // so any old save whose saved PC is inside a shortened function lands in
                        // harmless whitespace and cleanly hits '}' to return instead of falling out.
                        int lastBrace = norm.LastIndexOf('}');
                        if (lastBrace < 0)
                            throw new InvalidOperationException("Missing closing brace in replacement for " + funcName);
                        string padded = norm.Substring(0, lastBrace) + new string(' ', pad) + norm.Substring(lastBrace);
                        if (padded.Length != origBlen)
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
            string text = Latin1.GetString(rawBytes);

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
            text = ReplaceFunctionExactRaw(text, "LoadBox", lbNew);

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

            // Reuse already-existing unused functions TypeBeginNOHI() / TypeBeginNOHO() instead of
            // injecting new function names, so old saves' pre-parsed function tables always find them.
            text = ReplaceFunctionExact(text, "TypeBeginNOHI",
                "function TypeBeginNOHI()\r\n{\r\n" + upgradeBoxes + "\r\n}");
            text = ReplaceFunctionExact(text, "TypeBeginNOHO",
                "function TypeBeginNOHO()\r\n{\r\nFade(\"@boxTH\",$BoxFadeTime,0,null,false);Fade(\"@boxH\",$BoxFadeTime,0,null,true);\r\n}");

            text = ReplaceFunctionExact(text, "SetTextEXH",
@"function SetTextEXH()
{
TypeBeginNOHI();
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

            text = ReplaceFunctionExact(text, "SetTextEXCColor",
@"function SetTextEXCColor($テキストカラー設定)
{
TypeBeginNOHI();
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
                             "TypeBeginNOHO();");
                text = ReplaceFunctionExactRaw(text, name, body);
            }

            var redir0 = new[] {
                new[] { "TypeBeginCI", "TypeBeginHI" }, new[] { "TypeBeginRI", "TypeBeginHI" }, new[] { "TypeBeginLI", "TypeBeginHI" },
                new[] { "TypeBeginCO", "TypeBeginHO" }, new[] { "TypeBeginRO", "TypeBeginHO" }, new[] { "TypeBeginLO", "TypeBeginHO" },
                new[] { "TypeBeginCIFO", "TypeBeginHIFO" }, new[] { "TypeBeginRIFO", "TypeBeginHIFO" }, new[] { "TypeBeginLIFO", "TypeBeginHIFO" },
                new[] { "TypeBeginCIO", "TypeBeginHIO" }, new[] { "TypeBeginRIO", "TypeBeginHIO" }, new[] { "TypeBeginLIO", "TypeBeginHIO" },
                new[] { "TypeBeginEXIO", "TypeBeginHIO" }
            };
            foreach (var r in redir0)
                text = ReplaceFunctionExact(text, r[0], "function " + r[0] + "()\r\n{\r\n" + r[1] + "();\r\n}");

            var redir1 = new[] {
                new[] { "TypeBeginTimeCI", "TypeBeginTimeHI" }, new[] { "TypeBeginTimeRI", "TypeBeginTimeHI" }, new[] { "TypeBeginTimeLI", "TypeBeginTimeHI" },
                new[] { "TypeBeginTimeCO", "TypeBeginTimeHO" }, new[] { "TypeBeginTimeRO", "TypeBeginTimeHO" }, new[] { "TypeBeginTimeLO", "TypeBeginTimeHO" },
                new[] { "TypeBeginTimeCIFO", "TypeBeginTimeHIFO" }, new[] { "TypeBeginTimeRIFO", "TypeBeginTimeHIFO" }, new[] { "TypeBeginTimeLIFO", "TypeBeginTimeHIFO" }
            };
            foreach (var r in redir1)
                text = ReplaceFunctionExact(text, r[0], "function " + r[0] + "($t)\r\n{\r\n" + r[1] + "($t);\r\n}");

            foreach (string src in new[] { "TypeBeginTimeCIO", "TypeBeginTimeRIO", "TypeBeginTimeLIO" })
                text = ReplaceFunctionExact(text, src, "function " + src + "($t1,$t2)\r\n{\r\nTypeBeginTimeHIO($t1,$t2);\r\n}");

            byte[] outBytes = Latin1.GetBytes(text);
            if (outBytes.Length != origLen)
                throw new InvalidOperationException("function.nss length changed: " + outBytes.Length + " != " + origLen);
            return outBytes;
        }

        public static byte[] PatchFunctionStandNss(byte[] rawBytes)
        {
            int origLen = rawBytes.Length;
            string text = Latin1.GetString(rawBytes);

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

            string fwBodyCore = "\r\n{\r\n" + slotAlloc + "\r\n" +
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

            // Fix duplicate SetNwH (2nd occurrence is actually SetNwCH in original script)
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
            text = ReplaceFunctionExact(text, "FwC", "function FwC($画像,$回想判定)" + fwBodyCore);
            foreach (string fn in new[] { "FwH", "FwL", "FwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + "($画像)" + fwBodyCore);
            foreach (string fn in new[] { "SetNwH", "SetNwC", "SetNwL", "SetNwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + setnwBody);
            foreach (string fn in new[] { "NwH", "NwC", "NwL", "NwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + nwBody);
            foreach (string fn in new[] { "FadeFwH", "FadeFwC", "FadeFwL", "FadeFwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + fadefwBody);
            foreach (string fn in new[] { "DeleteFwH", "DeleteFwC", "DeleteFwL", "DeleteFwR" })
                text = ReplaceFunctionExact(text, fn, "function " + fn + delfwBody);

            byte[] outBytes = Latin1.GetBytes(text);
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
            string cgPath = Path.Combine(gameDir, "cg.npa");
            string cg2Path = Path.Combine(gameDir, "cg2.npa");
            if (!File.Exists(nssPath) || !File.Exists(cgPath))
                throw new FileNotFoundException("该目录缺少游戏核心文件（nss.npa / cg.npa），请确认选择了正确的《邪念篇》游戏根目录。");

            string backupDir = Path.Combine(gameDir, "backup_vertical");
            string horizDir = Path.Combine(gameDir, "patch_horizontal");
            Directory.CreateDirectory(backupDir);
            Directory.CreateDirectory(horizDir);

            // 1. Pristine backup (never overwrite existing backup)
            string bakNss = Path.Combine(backupDir, "nss.npa");
            string bakCg2 = Path.Combine(backupDir, "cg2.npa");
            string horizCg2 = Path.Combine(horizDir, "cg2.npa");
            if (!File.Exists(bakNss)) { File.Copy(nssPath, bakNss); log("已备份原版 nss.npa -> backup_vertical\\nss.npa"); }
            if (File.Exists(cg2Path) && !File.Exists(bakCg2) && !File.Exists(horizCg2))
            {
                File.Copy(cg2Path, bakCg2);
                log("已备份原有 cg2.npa -> backup_vertical\\cg2.npa");
            }

            // 2. Patch nss.npa from pristine backup
            log("正在解包并修补 nss.npa（等长原位替换，保留 Shift-JIS/GBK 混合编码）...");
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

            // 4. Write wide textures into cg2.npa (creating a new standalone cg2.npa if the game has none)
            log("正在生成宽版文字栏封包 cg2.npa...");
            NpaArchive cg2Arc;
            if (File.Exists(bakCg2))
            {
                cg2Arc = NpaArchive.ReadFull(bakCg2);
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
                if (!inserted)
                {
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes("sys"), EntryType = 1, EntryId = 0, Content = null });
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv"), EntryType = 1, EntryId = 0, Content = null });
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv\thtextwindow_fw_wide.png"), EntryType = 2, EntryId = 0, Content = wideFw });
                    newEntries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv\thtextwindow_wide.png"), EntryType = 2, EntryId = 0, Content = widePlain });
                }
                cg2Arc.Entries = newEntries;
            }
            else
            {
                cg2Arc = new NpaArchive { Key1 = 100801, Key2 = 184944, Comp = 0, Enc = 1 };
                cg2Arc.Entries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes("sys"), EntryType = 1, EntryId = 0, Content = null });
                cg2Arc.Entries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv"), EntryType = 1, EntryId = 1, Content = null });
                cg2Arc.Entries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv\thtextwindow_fw_wide.png"), EntryType = 2, EntryId = 2, Content = wideFw });
                cg2Arc.Entries.Add(new NpaEntry { NameBytes = Encoding.ASCII.GetBytes(@"sys\adv\thtextwindow_wide.png"), EntryType = 2, EntryId = 2, Content = widePlain });
            }

            // Recompute 1-based directory parent EntryIds (matching Muramasa NPA convention)
            var dirMap = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
            uint dirIdx = 0;
            foreach (var ent in cg2Arc.Entries)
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
            cg2Arc.WriteFull(cg2Path);
            File.Copy(cg2Path, horizCg2, true);

            // Also write loose textures under cg2\sys\adv\ in case MuramasaAD_cn.exe does not auto-mount cg2.npa
            string looseAdvDir = Path.Combine(gameDir, "cg2", "sys", "adv");
            Directory.CreateDirectory(looseAdvDir);
            File.WriteAllBytes(Path.Combine(looseAdvDir, "thtextwindow_wide.png"), widePlain);
            File.WriteAllBytes(Path.Combine(looseAdvDir, "thtextwindow_fw_wide.png"), wideFw);
            log("已生成横排 cg2.npa 与松散贴图 cg2\\sys\\adv\\。");

            // 5. Optionally convert all existing FD saves
            if (convertSaves)
            {
                int n = ConvertAllSaves(gameDir, horizFn, horizStand, customSaveRoot, log, true);
                log("已同步转换 " + n + " 个《邪念篇》存档为横排格式。");
            }
        }

        public static void RestoreVertical(string gameDir, bool convertSaves, string customSaveRoot, Action<string> log)
        {
            string backupDir = Path.Combine(gameDir, "backup_vertical");
            string bakNss = Path.Combine(backupDir, "nss.npa");
            string bakCg2 = Path.Combine(backupDir, "cg2.npa");
            string cg2Path = Path.Combine(gameDir, "cg2.npa");
            if (!File.Exists(bakNss))
                throw new FileNotFoundException("未找到 backup_vertical\\nss.npa 备份文件，无法还原（可能尚未打过补丁）。");

            File.Copy(bakNss, Path.Combine(gameDir, "nss.npa"), true);
            string loosePlain = Path.Combine(gameDir, "cg2", "sys", "adv", "thtextwindow_wide.png");
            string looseFw = Path.Combine(gameDir, "cg2", "sys", "adv", "thtextwindow_fw_wide.png");
            if (File.Exists(loosePlain)) File.Delete(loosePlain);
            if (File.Exists(looseFw)) File.Delete(looseFw);
            if (File.Exists(bakCg2))
            {
                File.Copy(bakCg2, cg2Path, true);
                log("已还原原版竖排 nss.npa 与 cg2.npa。");
            }
            else
            {
                if (File.Exists(cg2Path)) File.Delete(cg2Path);
                log("已还原原版竖排 nss.npa 并移除补丁生成的 cg2.npa 及松散贴图。");
            }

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
                    log("已同步转换 " + n + " 个《邪念篇》存档为原版竖排格式。");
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

            // Match only Janen-hen (邪念篇 / 邪念編) save folders so main-game saves are untouched
            foreach (var gameFolder in Directory.GetDirectories(nitroRoot))
            {
                string gName = Path.GetFileName(gameFolder);
                if (!gName.Contains("邪念")) continue;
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
                byte b0 = (byte)((CryptoZlib.JANEN_TABLE[payload[0]] - k) & 0xFF);
                byte b1 = (byte)((CryptoZlib.JANEN_TABLE[payload[1]] - k) & 0xFF);
                if (b0 == 0x78 && (b1 == 0x01 || b1 == 0x5E || b1 == 0x9C || b1 == 0xDA))
                {
                    byte[] test = (byte[])payload.Clone();
                    int lim = Math.Min(test.Length, 0x1000);
                    for (int j = 0; j < lim; j++)
                        test[j] = (byte)((CryptoZlib.JANEN_TABLE[test[j]] - k) & 0xFF);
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

                if (end + 139 >= frames.Length) continue;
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
}

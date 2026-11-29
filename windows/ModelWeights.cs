using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LocalWispr {
    internal static class ModelWeights {
        public static void Validate(string path) {
            try {
                using (var stream = File.OpenRead(path))
                using (var reader = new BinaryReader(stream, Encoding.UTF8)) {
                    if (reader.ReadUInt32() != 0x46554747) throw new InvalidDataException();
                    uint version = reader.ReadUInt32();
                    if (version < 2 || version > 3) throw new InvalidDataException();
                    reader.ReadUInt64();
                    ulong count = reader.ReadUInt64();
                    if (count > 100000) throw new InvalidDataException();
                    string name = "", architecture = "";
                    uint blocks = 0, embedding = 0;
                    for (ulong i = 0; i < count; i++) {
                        string key = ReadString(reader);
                        uint type = reader.ReadUInt32();
                        if (key == "general.name" && type == 8) name = ReadString(reader);
                        else if (key == "general.architecture" && type == 8) architecture = ReadString(reader);
                        else if (key == "qwen2.block_count" && type == 4) blocks = reader.ReadUInt32();
                        else if (key == "qwen2.embedding_length" && type == 4) embedding = reader.ReadUInt32();
                        else Skip(reader, type, 0);
                        if (name.Length > 0 && architecture.Length > 0 && blocks > 0 && embedding > 0) break;
                    }
                    if (architecture != "qwen2" || blocks != 24 || embedding != 896 ||
                        !Regex.IsMatch(name, @"qwen2[._ -]*5.*0[._ -]*5b.*instruct", RegexOptions.IgnoreCase))
                        throw new InvalidDataException();
                }
            } catch (Exception ex) {
                if (!(ex is IOException) && !(ex is ArgumentException) && !(ex is UnauthorizedAccessException)) throw;
                throw new InvalidOperationException("Lightweight supports only Qwen 2.5 0.5B Instruct GGUF weights. Re-extract the bundled model.");
            }
        }
        private static string ReadString(BinaryReader reader) {
            ulong length = reader.ReadUInt64();
            if (length > 1048576 || length > (ulong)(reader.BaseStream.Length - reader.BaseStream.Position)) throw new InvalidDataException();
            return Encoding.UTF8.GetString(reader.ReadBytes((int)length));
        }
        private static void Skip(BinaryReader reader, uint type, int depth) {
            if (depth > 2) throw new InvalidDataException();
            if (type == 8) { ReadString(reader); return; }
            if (type == 9) {
                uint element = reader.ReadUInt32(); ulong count = reader.ReadUInt64();
                if (count > 1000000) throw new InvalidDataException();
                for (ulong i = 0; i < count; i++) Skip(reader, element, depth + 1);
                return;
            }
            int size = type == 0 || type == 1 || type == 7 ? 1 : type == 2 || type == 3 ? 2 :
                type == 4 || type == 5 || type == 6 ? 4 : type == 10 || type == 11 || type == 12 ? 8 : 0;
            if (size == 0 || reader.BaseStream.Position + size > reader.BaseStream.Length) throw new InvalidDataException();
            reader.BaseStream.Seek(size, SeekOrigin.Current);
        }
    }
}

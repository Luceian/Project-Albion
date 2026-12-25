// Bounded PCM decoder for the package's small mono WAV. No Unity dependencies.
using System;
using System.IO;
using System.Text;

namespace ConquerorVisuals
{
    internal static class AlbionSonarWave
    {
        internal const int MaximumBytes = 2 * 1024 * 1024;

        internal static float[] Decode(byte[] bytes, out int sampleRate)
        {
            sampleRate = 0;
            if (bytes == null || bytes.Length < 44 || bytes.Length > MaximumBytes)
                throw new InvalidDataException("Invalid sonar WAV size.");
            using (var stream = new MemoryStream(bytes, false))
            using (var reader = new BinaryReader(stream, Encoding.ASCII))
            {
                if (new string(reader.ReadChars(4)) != "RIFF") throw new InvalidDataException("Expected RIFF.");
                uint size = reader.ReadUInt32();
                if ((long)size + 8 != bytes.Length || new string(reader.ReadChars(4)) != "WAVE")
                    throw new InvalidDataException("Invalid WAVE container.");
                bool formatFound = false;
                int dataOffset = -1, dataBytes = 0;
                while (stream.Position + 8 <= stream.Length)
                {
                    string kind = new string(reader.ReadChars(4));
                    uint chunkBytes = reader.ReadUInt32();
                    long end = stream.Position + chunkBytes;
                    if (end > stream.Length) throw new InvalidDataException("Truncated WAV chunk.");
                    if (kind == "fmt ")
                    {
                        if (formatFound || chunkBytes < 16) throw new InvalidDataException("Invalid WAV format chunk.");
                        int format = reader.ReadUInt16(), channels = reader.ReadUInt16();
                        sampleRate = reader.ReadInt32();
                        int byteRate = reader.ReadInt32(), block = reader.ReadUInt16(), bits = reader.ReadUInt16();
                        if (format != 1 || channels != 1 || bits != 16 || block != 2 ||
                            (sampleRate != 44100 && sampleRate != 48000) || byteRate != sampleRate * 2)
                            throw new InvalidDataException("Expected mono 16-bit PCM at 44100 or 48000 Hz.");
                        formatFound = true;
                    }
                    else if (kind == "data")
                    {
                        if (dataOffset >= 0) throw new InvalidDataException("Duplicate WAV data.");
                        dataOffset = (int)stream.Position;
                        dataBytes = (int)chunkBytes;
                    }
                    stream.Position = end + (chunkBytes & 1);
                    if (stream.Position > stream.Length) throw new InvalidDataException("Missing WAV chunk padding.");
                }
                if (stream.Position != stream.Length || !formatFound || dataOffset < 0 ||
                    dataBytes < 2 || (dataBytes & 1) != 0 || dataBytes > sampleRate * 2 * 15)
                    throw new InvalidDataException("Missing or invalid sonar PCM samples.");
                stream.Position = dataOffset;
                float[] samples = new float[dataBytes / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = reader.ReadInt16() / 32768f;
                return samples;
            }
        }
    }
}

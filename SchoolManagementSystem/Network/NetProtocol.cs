using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace SchoolManagementSystem.Network
{
    // Shared by the Server (inside the main app) and the Client application.
    //
    // TCP is a byte STREAM, not a list of messages, so one Read can return half a
    // message or two messages together. To find where each message starts and ends
    // we use LENGTH-PREFIX FRAMING:
    //     [4 bytes: payload length, big-endian][payload bytes: UTF-8 text]
    //
    // Messages are text commands whose fields are separated by '|', e.g.
    //     GET_STUDENT|1235        STUDENT|1235|reem mohamed|Grade 10-A|Female|0123
    public static class NetProtocol
    {
        public const int DefaultPort = 5000;
        public const char Separator = '|';
        private const int MaxMessageBytes = 64 * 1024;

        // Encode text to UTF-8, add the 4-byte length header and write it in ONE call.
        public static async Task SendAsync(
            NetworkStream stream, string message, CancellationToken token)
        {
            byte[] payload = Encoding.UTF8.GetBytes(message);

            if (payload.Length > MaxMessageBytes)
                throw new ArgumentException("Message is too large.");

            byte[] frame = new byte[4 + payload.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame, payload.Length);
            Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);

            await stream.WriteAsync(frame, 0, frame.Length, token);
            await stream.FlushAsync(token);
        }

        // Reads exactly one message. Returns null when the other side closed the connection.
        public static async Task<string?> ReceiveAsync(
            NetworkStream stream, CancellationToken token)
        {
            byte[] header = new byte[4];

            if (!await ReadExactAsync(stream, header, token))
                return null;

            int length = BinaryPrimitives.ReadInt32BigEndian(header);

            if (length < 0 || length > MaxMessageBytes)
                throw new IOException("Invalid message length received.");

            byte[] payload = new byte[length];

            if (length > 0 && !await ReadExactAsync(stream, payload, token))
                return null;

            return Encoding.UTF8.GetString(payload);
        }

        // ReadAsync may return fewer bytes than requested, so loop until the buffer is full.
        private static async Task<bool> ReadExactAsync(
            NetworkStream stream, byte[] buffer, CancellationToken token)
        {
            int offset = 0;

            while (offset < buffer.Length)
            {
                int read = await stream.ReadAsync(
                    buffer, offset, buffer.Length - offset, token);

                if (read == 0)
                    return false; // remote side disconnected

                offset += read;
            }

            return true;
        }

        // Removes the separator and line breaks from free text so it cannot break a message.
        public static string Clean(string? text) =>
            (text ?? "").Replace(Separator, '/').Replace('\r', ' ').Replace('\n', ' ').Trim();
    }
}

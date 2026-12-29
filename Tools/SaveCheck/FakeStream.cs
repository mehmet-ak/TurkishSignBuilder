using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Colossal.Serialization.Entities;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Oyunun IWriter/IReader arayüzlerinin bellek üstündeki karşılığı. Gerçek BinaryWriter Unity'nin yerel belleğini
    /// istediği için oyun dışında çalışmaz. Yalnızca modun kullandığı int ve byte üyeleri desteklenir.
    /// </summary>
    internal sealed class FakeStream : RealProxy
    {
        public readonly List<byte> Bytes;
        public int Position;

        private FakeStream(Type type, List<byte> bytes) : base(type) => Bytes = bytes;

        public static FakeStream CreateWriter() => new FakeStream(typeof(IWriter), new List<byte>());
        public static FakeStream CreateReader(IEnumerable<byte> bytes) => new FakeStream(typeof(IReader), new List<byte>(bytes));

        public IWriter Writer => (IWriter)GetTransparentProxy();
        public IReader Reader => (IReader)GetTransparentProxy();

        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var type = ((MethodInfo)call.MethodBase).GetParameters()[0].ParameterType;
            if (call.MethodName == "Write" && type == typeof(int))
                Bytes.AddRange(BitConverter.GetBytes((int)call.Args[0]));
            else if (call.MethodName == "Write" && type == typeof(byte))
                Bytes.Add((byte)call.Args[0]);
            else if (call.MethodName == "Read" && type == typeof(int).MakeByRefType())
                return Return(call, BitConverter.ToInt32(Take(4), 0));
            else if (call.MethodName == "Read" && type == typeof(byte).MakeByRefType())
                return Return(call, Take(1)[0]);
            else
                return new ReturnMessage(new NotSupportedException($"{call.MethodName}({type})"), call);
            return new ReturnMessage(null, null, 0, call.LogicalCallContext, call);
        }

        private static ReturnMessage Return(IMethodCallMessage call, object value)
        {
            return new ReturnMessage(null, new[] { value }, 1, call.LogicalCallContext, call);
        }

        private byte[] Take(int count)
        {
            var result = Bytes.GetRange(Position, count).ToArray();
            Position += count;
            return result;
        }
    }
}

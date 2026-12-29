using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Colossal.UI.Binding;
using ValueType = cohtml.Net.ValueType;

namespace TurkishSignBuilder.Tools
{
    /// <summary>cohtml yerine trigger argümanlarını bellekten okur. Yanlış tipte okuma, oyundaki gibi hata sayılır.</summary>
    internal sealed class FakeReader : IJsonReader
    {
        private readonly Queue<object> m_Arguments;
        private Array m_Array;
        private object m_Element;

        public FakeReader(object[] arguments) => m_Arguments = new Queue<object>(arguments);

        public int Remaining => m_Arguments.Count;
        public string debugName => "fake";

        private object Peek() => m_Element ?? (m_Arguments.Count > 0 ? m_Arguments.Peek() : null);

        private T Take<T>()
        {
            if (!(Peek() is T value))
                throw new InvalidOperationException($"Expected {typeof(T).Name}, got {Peek()?.GetType().Name ?? "null"}");
            if (m_Element != null)
                m_Element = null;
            else
                m_Arguments.Dequeue();
            return value;
        }

        public void Read(out bool value) => value = Take<bool>();
        public void Read(out int value) => value = Take<int>();
        public void Read(out string value) => value = Take<string>();
        public void Read(out uint value) => throw new NotSupportedException();
        public void Read(out ulong value) => throw new NotSupportedException();
        public void Read(out long value) => throw new NotSupportedException();
        public void Read(out float value) => throw new NotSupportedException();
        public void Read(out double value) => throw new NotSupportedException();

        public ulong ReadArrayBegin()
        {
            m_Array = Take<Array>();
            return (ulong)m_Array.Length;
        }

        public void ReadArrayElement(ulong index) => m_Element = m_Array.GetValue((long)index);
        public void ReadArrayEnd() => m_Array = null;

        public ValueType PeekValueType()
        {
            switch (Peek())
            {
                case null: return ValueType.Null;
                case Array _: return ValueType.Array;
                case string _: return ValueType.String;
                case bool _: return ValueType.Boolean;
                default: return ValueType.Number;
            }
        }

        public void SkipValue() => Take<object>();
        public int GetArgumentsCount() => m_Arguments.Count;
        public ulong ReadMapBegin() => throw new NotSupportedException();
        public void ReadMapKeyValue() => throw new NotSupportedException();
        public void ReadMapEnd() => throw new NotSupportedException();
        public bool ReadProperty(string name) => throw new NotSupportedException();
    }

    /// <summary>
    /// Yazılanı JSON metnine çevirir. cohtml dizi boyutunu baştan ister; bildirilenle yazılan öğe sayısı tutmazsa hata verir.
    /// </summary>
    internal sealed class FakeWriter : IJsonWriter
    {
        private sealed class Scope
        {
            public bool IsArray;
            public uint Expected;
            public uint Count;
        }

        private readonly StringBuilder m_Text = new StringBuilder();
        private readonly Stack<Scope> m_Scopes = new Stack<Scope>();
        private bool m_AfterName;

        public string debugName => "fake";
        public override string ToString() => m_Text.ToString();

        private void BeginValue()
        {
            if (m_AfterName)
            {
                m_AfterName = false;
                return;
            }

            if (m_Scopes.Count == 0)
                return;
            var scope = m_Scopes.Peek();
            if (!scope.IsArray)
                throw new InvalidOperationException("Value written into an object without a property name");
            if (scope.Count++ > 0)
                m_Text.Append(',');
        }

        private void End(bool isArray)
        {
            var scope = m_Scopes.Pop();
            if (scope.IsArray != isArray || m_AfterName || isArray && scope.Count != scope.Expected)
                throw new InvalidOperationException($"Unbalanced scope: array={scope.IsArray}, {scope.Count}/{scope.Expected} items");
            m_Text.Append(isArray ? ']' : '}');
        }

        public void TypeBegin(string name)
        {
            BeginValue();
            m_Scopes.Push(new Scope());
            m_Text.Append('{');
        }

        public void TypeEnd() => End(false);

        public void ArrayBegin(uint size)
        {
            BeginValue();
            m_Scopes.Push(new Scope { IsArray = true, Expected = size });
            m_Text.Append('[');
        }

        public void ArrayEnd() => End(true);

        public void PropertyName(string name)
        {
            if (m_AfterName || m_Scopes.Peek().IsArray)
                throw new InvalidOperationException($"Unexpected property name {name}");
            if (m_Scopes.Peek().Count++ > 0)
                m_Text.Append(',');
            m_Text.Append('"').Append(name).Append("\":");
            m_AfterName = true;
        }

        private void Raw(string text)
        {
            BeginValue();
            m_Text.Append(text);
        }

        public void WriteNull() => throw new InvalidOperationException("null written");
        public void Write(bool value) => Raw(value ? "true" : "false");
        public void Write(int value) => Raw(value.ToString(CultureInfo.InvariantCulture));
        public void Write(string value) => Raw('"' + (value ?? throw new InvalidOperationException("null string written")) + '"');
        public void Write(uint value) => throw new NotSupportedException();
        public void Write(long value) => throw new NotSupportedException();
        public void Write(ulong value) => throw new NotSupportedException();
        public void Write(float value) => throw new NotSupportedException();
        public void Write(double value) => throw new NotSupportedException();
        public void MapBegin(uint size) => throw new NotSupportedException();
        public void MapEnd() => throw new NotSupportedException();
    }
}

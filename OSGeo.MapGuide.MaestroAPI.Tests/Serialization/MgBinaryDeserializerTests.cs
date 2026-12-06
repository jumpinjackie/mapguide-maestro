#region Disclaimer / License

// Copyright (C) 2026, Jackie Ng
// https://github.com/jumpinjackie/mapguide-maestro
//
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public
// License as published by the Free Software Foundation; either
// version 2.1 of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free Software
// Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301  USA
//

#endregion Disclaimer / License

using OSGeo.MapGuide.MaestroAPI.Serialization;
using System;
using System.IO;
using System.Text;
using Xunit;

namespace OSGeo.MapGuide.MaestroAPI.Tests.Serialization
{
    public class MgBinaryDeserializerTests
    {
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(4)]
        public void ReadInternalString_SupportsProtocolCharacterWidths(int charWidth)
        {
            Encoding encoding;
            switch (charWidth)
            {
                case 1:
                    encoding = Encoding.UTF8;
                    break;
                case 2:
                    encoding = Encoding.Unicode;
                    break;
                default:
                    encoding = new UTF32Encoding(false, false);
                    break;
            }

            using (var stream = new MemoryStream())
            {
                stream.WriteByte((byte)charWidth);
                stream.Write(BitConverter.GetBytes((int)6), 0, 4);

                byte[] data = encoding.GetBytes("Linux\0");
                stream.Write(data, 0, data.Length);
                stream.Position = 0;

                var deserializer = new MgBinaryDeserializer(stream, new System.Version(4, 0));
                Assert.Equal("Linux", deserializer.ReadInternalString());
            }
        }

        [Fact]
        public void ReadInternalString_HandlesZeroLength()
        {
            using (var stream = new MemoryStream(new byte[] { 4, 0, 0, 0, 0 }))
            {
                var deserializer = new MgBinaryDeserializer(stream, new System.Version(4, 0));
                Assert.Equal(string.Empty, deserializer.ReadInternalString());
            }
        }
    }
}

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

using Maestro.Editors.MapDefinition;
using Xunit;

namespace OSGeo.MapGuide.MaestroAPI.Tests
{
    public class ScaleListGeneratorTests
    {
        [Fact]
        public void ExponentialGenerationIncludesEndpoints()
        {
            var values = ScaleListGenerator.GenerateScales(
                1000,
                100000,
                ScaleGenerationMethod.Exponential,
                ScaleRoundingMethod.None,
                5);

            Assert.Equal(1000, values[0]);
            Assert.Equal(100000, values[values.Length - 1]);
            Assert.Equal(5, values.Length);
        }

        [Fact]
        public void LinearGenerationIncludesEndpoints()
        {
            var values = ScaleListGenerator.GenerateScales(
                100,
                500,
                ScaleGenerationMethod.Linear,
                ScaleRoundingMethod.None,
                5);

            Assert.Equal(100, values[0]);
            Assert.Equal(500, values[values.Length - 1]);
        }

        [Fact]
        public void ExponentialGenerationWithZeroMinimumIncludesEndpoints()
        {
            var values = ScaleListGenerator.GenerateScales(
                0,
                100,
                ScaleGenerationMethod.Exponential,
                ScaleRoundingMethod.None,
                5);

            Assert.Equal(0, values[0]);
            Assert.Equal(100, values[values.Length - 1]);
        }

        [Fact]
        public void ExponentialGenerationPreservesEndpointsAfterRounding()
        {
            var values = ScaleListGenerator.GenerateScales(
                1001,
                99999,
                ScaleGenerationMethod.Exponential,
                ScaleRoundingMethod.Regular,
                5);

            Assert.Equal(1001, values[0]);
            Assert.Equal(99999, values[values.Length - 1]);
        }
    }
}

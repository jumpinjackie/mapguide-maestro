#region Disclaimer / License

// Copyright (C) 2010, Jackie Ng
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

using OSGeo.MapGuide.ObjectModels;
using System;
using System.Collections.Generic;

namespace Maestro.Editors.MapDefinition
{
    internal enum ScaleGenerationMethod
    {
        Linear,
        Exponential
    }

    internal enum ScaleRoundingMethod
    {
        None,
        Regular,
        Pretty
    }

    internal static class ScaleListGenerator
    {
        public static double[] GenerateScales(double minScale, double maxScale, ScaleGenerationMethod method, ScaleRoundingMethod rounding, int scaleCount)
        {
            Check.ThatPreconditionIsMet(minScale < maxScale, $"{nameof(minScale)} < {nameof(maxScale)}"); //NOXLATE
            Check.ThatPreconditionIsMet(scaleCount > 0, $"{nameof(scaleCount)} > 0"); //NOXLATE
            List<double> vals = new List<double>();
            if (method == ScaleGenerationMethod.Linear)
            {
                double inc = (double)(maxScale - minScale) / (double)scaleCount;
                double cur = (double)minScale;
                for (int i = 0; i < scaleCount; i++)
                {
                    vals.Add(cur);
                    cur += inc;
                }

                //In case the rounding sucks
                vals[(int)(scaleCount - 1)] = (double)maxScale;
            }
            else if (method == ScaleGenerationMethod.Exponential)
            {
                if (scaleCount == 1)
                {
                    vals.Add(maxScale);
                }
                else if (minScale > 0)
                {
                    double ratio = maxScale / minScale;
                    for (int i = 0; i < scaleCount; i++)
                    {
                        double position = (double)i / (scaleCount - 1);
                        vals.Add(minScale * Math.Pow(ratio, position));
                    }
                }
                else
                {
                    for (int i = 0; i < scaleCount; i++)
                    {
                        double position = (double)i / (scaleCount - 1);
                        vals.Add(minScale + (maxScale - minScale) * position);
                    }
                }
            }
            else
            {
                vals.Clear();
                double span = (double)maxScale - (double)minScale;
                double b = Math.Log10((double)maxScale / (double)(scaleCount - 1));

                for (int i = 0; i < scaleCount; i++)
                {
                    vals.Add(Math.Pow(i, b) + (double)minScale);
                }
            }

            if (rounding == ScaleRoundingMethod.Regular || rounding == ScaleRoundingMethod.Pretty)
            {
                for (int i = 0; i < vals.Count; i++)
                {
                    vals[i] = Math.Round(vals[i]);
                }
            }

            if (rounding == ScaleRoundingMethod.Pretty)
            {
                for (int i = 0; i < vals.Count; i++)
                {
                    if (vals[i] <= 0)
                        continue;

                    int group = (int)Math.Floor(Math.Log10(vals[i]));
                    group--;

                    vals[i] = Math.Round(Math.Round((vals[i] / Math.Pow(10, group))) * Math.Pow(10, group));
                }
            }

            if (vals.Count > 0)
            {
                vals[0] = minScale;
                vals[vals.Count - 1] = maxScale;
            }

            //Sort and weed out dupes
            var sorted = new SortedList<double, double>();
            foreach (var d in vals)
            {
                if (!sorted.ContainsKey(d))
                    sorted.Add(d, d);
            }

            return new List<double>(sorted.Keys).ToArray();
        }
    }
}
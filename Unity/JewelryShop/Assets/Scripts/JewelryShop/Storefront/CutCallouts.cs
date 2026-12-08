using System;
using System.Collections.Generic;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The Loupe View's callout parts for one Cut (ADR-0029): the team fills in the text.
    /// An entry with an empty name or line shows no callout.</summary>
    [CreateAssetMenu(fileName = "CutCallouts", menuName = "JewelryShop/Cut Callouts")]
    public sealed class CutCallouts : ScriptableObject
    {
        [Serializable]
        private struct Part
        {
            public string Name;
            [Tooltip("One plain line a Customer can read.")]
            public string Line;
            [Tooltip("A point on the Gem as a share of its mesh bounding box: each axis -0.5 to "
                + "0.5 from the box center.")]
            public Vector3 Point;
        }

        [SerializeField] private GemCut _cut;
        [SerializeField] private Part[] _parts = { };

        /// <summary>The Cut these parts describe.</summary>
        public GemCut Cut => _cut;

        /// <summary>The parts, for <see cref="LoupeCallouts.Build"/>.</summary>
        public IReadOnlyList<CutPart> Parts
        {
            get
            {
                var list = new List<CutPart>();
                foreach (var part in _parts ?? new Part[0])
                    list.Add(new CutPart(part.Name, part.Line,
                        new InclusionVec3(part.Point.x, part.Point.y, part.Point.z)));
                return list;
            }
        }
    }
}

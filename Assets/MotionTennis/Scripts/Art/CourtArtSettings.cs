using System;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [CreateAssetMenu(menuName = "Motion Tennis/Court Art Settings")]
    public sealed class CourtArtSettings : ScriptableObject
    {
        [TextArea] public string Status = "Proposed visual dimensions only. Not authoritative collision or tennis-rule configuration.";
        [Min(1)] public float CourtLength = 24;
        [Min(1)] public float DoublesWidth = 11;
        [Min(1)] public float SinglesWidth = 8.2f;
        [Min(.1f)] public float ServiceDistance = 6.4f;
        [Min(.01f)] public float LineWidth = .05f;
        [Min(.01f)] public float BaselineWidth = .08f;
        [Min(.02f)] public float CenterMarkLength = .15f;
        [Min(1)] public float NetSpan = 12.8f;
        [Min(.1f)] public float NetPostHeight = 1.07f;
        [Min(.1f)] public float NetCenterHeight = .92f;
        [Min(.01f)] public float NetTapeHeight = .055f;
        [Min(1)] public float RunoffWidth = 22;
        [Min(1)] public float RunoffLength = 40;
        [Min(1)] public int TriangleBudget = 60000;

        public void ValidateDimensions()
        {
            if (!(CourtLength > 0 && DoublesWidth > SinglesWidth && SinglesWidth > 0 &&
                ServiceDistance > 0 && ServiceDistance < CourtLength / 2 &&
                LineWidth > 0 && LineWidth < .2f && BaselineWidth >= LineWidth && BaselineWidth < .3f &&
                CenterMarkLength >= BaselineWidth && NetSpan > DoublesWidth &&
                NetPostHeight > NetCenterHeight && NetCenterHeight > NetTapeHeight && NetTapeHeight > 0 &&
                RunoffWidth > NetSpan && RunoffLength > CourtLength && TriangleBudget > 0))
                throw new ArgumentException("Court art dimensions must define a positive, nested court, runoff and sagging net.");
        }
    }
}

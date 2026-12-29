using System;
using System.Collections.Generic;
using VRage.Game.ModAPI;
using VRageMath;

namespace ShipCoreFramework
{
    internal struct BlockKey : IEquatable<BlockKey>
    {
        internal readonly string TypeId;
        internal readonly string SubtypeId;
    
        internal BlockKey(string typeId, string subtypeId)
        {
            TypeId = typeId ?? string.Empty;
            SubtypeId = subtypeId ?? string.Empty;
        }
    
        public bool Equals(BlockKey other)
        {
            return string.Equals(TypeId, other.TypeId, StringComparison.Ordinal) &&
                   string.Equals(SubtypeId, other.SubtypeId, StringComparison.Ordinal);
        }
    
        public override bool Equals(object obj)
        {
            if (ReferenceEquals(null, obj)) return false;
            return obj is BlockKey && Equals((BlockKey)obj);
        }
    
        public override int GetHashCode()
        {
            unchecked
            {
                return ((TypeId != null ? TypeId.GetHashCode() : 0) * 397) ^ (SubtypeId != null ? SubtypeId.GetHashCode() : 0);
            }
        }
    }
    
    internal sealed class BlockLimitMatch
    {
        internal readonly BlockLimit Limit;
        internal readonly BlockType BlockType;
        internal readonly List<DirectionType> AllowedDirections;

        internal BlockLimitMatch(BlockLimit limit, BlockType blockType, List<DirectionType> allowedDirections)
        {
            Limit = limit;
            BlockType = blockType;
            AllowedDirections = allowedDirections;
        }
    }

    internal sealed class LimitBucket
    {
        internal double TotalWeight;
        internal double ConnectorWeight;
        internal readonly double[] DirectionWeights = new double[6];
        internal readonly object BucketLock = new object();
        internal readonly List<IMySlimBlock> Members = new List<IMySlimBlock>();
        internal readonly HashSet<IMySlimBlock> ConnectorMembers = new HashSet<IMySlimBlock>();

        public LimitBucket(double totalWeight)
        {
            TotalWeight = totalWeight;
        }
    }

    internal struct DirectionReferenceSnapshot
    {
        internal IMyCubeGrid Grid;
        internal Vector3 Forward;
        internal Vector3 Up;

        internal bool IsValid => Grid != null;
    }
}

using Content.Server._NF.River.Components;
using Content.Shared._NF.River.Events;
using Content.Shared._NF.River;
using Content.Shared._NF.River.Components;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared.Configuration;
using Robust.Shared.GameStates;
using Robust.Shared.Random;
using System.Numerics;

namespace Content.Server._NF.River.Systems;

public sealed partial class RiverNodeSystem : SharedRiverNodeSystem
{

    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;

    private float _accumulator;
    private readonly HashSet<Entity<RiverFlowReceiverComponent>> _receiversInRange = new();
    private NFRiverConfigComponent _riverConfigs = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeCvars();
        SubscribeLocalEvent<RiverNodeComponent, ComponentStartup>(SetupNode);
        SubscribeLocalEvent<RiverNodeComponent, ComponentShutdown>(OnNodeShutdown);
        SubscribeLocalEvent<RiverNodeComponent, ComponentGetState>(OnNodeGetState);
        SubscribeLocalEvent<NFRiverConfigComponent, ComponentStartup>(OnConfigStartup);

#if DEBUG
        _riverConfigs = new NFRiverConfigComponent();
#endif
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_riverConfigs.UseSpaceRivers)
        {
            return;
        }

        _accumulator += frameTime;
        if (_accumulator < UpdateRate)
        {
            return;
        }

        UpdateRiverFlowReceivers();
        _accumulator = 0f;
    }

    /// <summary>
    /// Checks which RiverFlowReceivers are close enough to river nodes to be influenced by them so that they are ready for more advanced calculations later.
    /// </summary>
    private void UpdateRiverFlowReceivers()
    {
        var nodeEnumerator = EntityQueryEnumerator<RiverNodeComponent>();

        // Clear all RiverFlowReceivers, ready to be rewritten.
        var flowReceivers = EntityQueryEnumerator<RiverFlowReceiverComponent>();
        while (flowReceivers.MoveNext(out var receiverUid, out var receiver))
        {
            receiver.InfluencingNodes.Clear();
        }
        flowReceivers.Dispose();

        // Checks which RiverFlowReceivers are close enough to node segments to be influenced by their controlling node, and adds them to a list.
        while (nodeEnumerator.MoveNext(out var node, out var nodeRiverComp))
        {
            if (nodeRiverComp == null)
            {
                continue;
            }

            var nodeCoord = _transform.GetMapCoordinates(node);

            //Todo: Replace with AABB check(?)
            foreach (var nextNetNode in nodeRiverComp.NextNodes)
            {
                _receiversInRange.Clear();
                var nextNode = GetEntity(nextNetNode);
                var nextNodeCoord = _transform.GetMapCoordinates(nextNode);
                var centrePoint = (nodeCoord.Position + nextNodeCoord.Position) * 0.5f;
                var lookUpRange = (nodeCoord.Position - centrePoint).Length() + nodeRiverComp.NodeRange;
                _lookup.GetEntitiesInRange<RiverFlowReceiverComponent>(nodeCoord.MapId, centrePoint, lookUpRange, _receiversInRange);
                foreach (var receiver in _receiversInRange)
                {
                    if (!receiver.Comp.InfluencingNodes.Contains(node))
                    {
                        receiver.Comp.InfluencingNodes.Add(node);
                    }
                }
            }
        }
        nodeEnumerator.Dispose();
    }

    /// <summary>
    /// Reads the Config Component and ensure the data is accessible to the server and client.
    /// </summary>
    /// <param name="uid">The ID of the Rule that contains the component</param>
    /// <param name="config">The component which holds all the configs</param>
    /// <param name="args">The event's arguments.</param>
    private void OnConfigStartup(EntityUid uid, NFRiverConfigComponent config, ComponentStartup args)
    {
        EnsureSaneConfigValues(config);
        _riverConfigs = config;

        RiverClientConfig eventConfig = new();
        eventConfig.UseSpaceRivers = config.UseSpaceRivers;
        var transferEvent = new TransferRiverConfigEvent(eventConfig);
        RaiseNetworkEvent(transferEvent);

        Dirty(uid, config);
    }

    /// <summary>
    /// Ensures that the YAML values do not reach beyond acceptable values.
    /// </summary>
    /// <param name="config">The river config component</param>
    private static void EnsureSaneConfigValues(NFRiverConfigComponent config)
    {
        // Most of these values were kind of eye-balled. Things within these ranges may still break things.
        config.ArterialRiverCrossingLength = Math.Clamp(config.ArterialRiverCrossingLength, 0f, 300f);
        config.ArterialRiverExpectedNodeRange = Math.Clamp(config.ArterialRiverExpectedNodeRange, 0f, 300f);
        config.ArterialRiverMaxSegmentDriftModifier = Math.Clamp(config.ArterialRiverMaxSegmentDriftModifier, 0f, 5f);
        config.ArterialRiverPairMaxBoundingAngle = Math.Clamp(config.ArterialRiverPairMaxBoundingAngle, 0d, 89d);
        config.RiverSegmentLength = Math.Clamp(config.RiverSegmentLength, 0f, 15000f);
        config.TributaryMinAngleFromExistingRiver = Math.Clamp(config.TributaryMinAngleFromExistingRiver, 0d, 90d);
        config.TributaryMaxAngle = Math.Clamp(config.TributaryMaxAngle, 0d, 90d);
        if (config.TributaryMinAngleFromExistingRiver > config.TributaryMaxAngle)
        {
            config.TributaryMinAngleFromExistingRiver = config.TributaryMaxAngle;
        }
        config.TributaryMinLength = Math.Clamp(config.TributaryMinLength, 0, 2000);
        config.TributaryMaxLength = Math.Clamp(config.TributaryMaxLength, 0, 2000);
        if (config.TributaryMinLength > config.TributaryMaxLength)
        {
            config.TributaryMinLength = config.TributaryMaxLength;
        }
        config.WellNodeAmount = Math.Clamp(config.WellNodeAmount, 3, 128);
        config.WellMaxExitAngle = Math.Clamp(config.WellMaxExitAngle, 0d, 90d);
        config.WellRadius = Math.Clamp(config.WellRadius, 0f, 1000f);
        config.WorldGenPOIConnectionRange = Math.Clamp(config.WorldGenPOIConnectionRange, 0f, 30000f);
        config.WorldGenMaxTributaries = Math.Clamp(config.WorldGenMaxTributaries, 0, 100);
        config.WorldGenMaxWells = Math.Clamp(config.WorldGenMaxWells, 0, 100);
        config.WorldGenGhostWellExclusionRange = Math.Clamp(config.WorldGenGhostWellExclusionRange, 200f, 15000f);
        config.WorldGenGhostWellMinDistance = Math.Clamp(config.WorldGenGhostWellMinDistance, 0f, 30000f);
        config.WorldGenGhostWellMaxDistance = Math.Clamp(config.WorldGenGhostWellMaxDistance, 0f, 30000f);
        if (config.WorldGenGhostWellMinDistance > config.WorldGenGhostWellMaxDistance)
        {
            config.WorldGenGhostWellMinDistance = config.WorldGenGhostWellMaxDistance;
        }
    }

    /// <summary>
    /// Sets up the river node when it's created.
    /// </summary>
    /// <param name="uid">The node to be set up</param>
    /// <param name="component">The node's RiverNodeComponent</param>
    /// <param name="args">Event arguments.</param>
    private void SetupNode(EntityUid uid, RiverNodeComponent component, ComponentStartup args)
    {
        if (!_riverConfigs.UseSpaceRivers)
        {
            return;
        }

        // Ensures the node doesn't get parented to a grid.        
        if (_transform.GetMap(uid) is { } currentMap) //If the uid's map is not null, assign the parent to currentMap
        {
            _transform.SetParent(uid, currentMap);
        }

        component.Location = _transform.GetWorldPosition(uid);

        _pvsOverride.AddGlobalOverride(uid);

        Dirty(uid, component);
    }

    /// <summary>
    /// Cleans up the node when it is deleted, and ensures any connected nodes do not point to non-existent nodes.
    /// </summary>
    /// <param name="uid">ID of the Node</param>
    /// <param name="component">Component of the Node</param>
    /// <param name="args">Event arguments</param>
    private void OnNodeShutdown(EntityUid uid, RiverNodeComponent component, ComponentShutdown args)
    {
        var netUid = GetNetEntity(uid);

        // Remove this node from all NextNodes
        var nextNodes = GetEntityList(component.NextNodes);
        foreach (var node in nextNodes)
        {
            if (!TryComp<RiverNodeComponent>(node, out var comp))
            {
                continue;
            }
            comp.PriorNodes.Remove(netUid);
            Dirty(node, comp);
        }

        // Remove this node from all PriorNodes
        var priorNodes = GetEntityList(component.PriorNodes);
        foreach (var node in priorNodes)
        {
            if (!TryComp<RiverNodeComponent>(node, out var comp))
            {
                continue;
            }
            comp.NextNodes.Remove(netUid);
            Dirty(node, comp);
        }
    }

    /// <summary>
    /// Manual networking of the RiverNodeComponent, ensures data is sent from the server to the Clients.
    /// </summary>
    /// <param name="uid">The node ID</param>
    /// <param name="component">The node's component</param>
    /// <param name="args">The Event Arguments</param>
    private static void OnNodeGetState(EntityUid uid, RiverNodeComponent component, ref ComponentGetState args)
    {
        args.State = new RiverNodeComponentState(component.Location, component.NextNodes, component.SegmentControlPointMultiplier, component.PriorNodes, component.FlowDirection, component.NodeRange, component.LockFlowDirection);
    }

    /// <summary>
    /// Calculates the relevant modifiers the void rivers impart on the shuttle's velocity/acceleration.
    /// </summary>
    /// <param name="shuttleUid">ID of the shuttle whose modifier is to be obtained</param>
    /// <param name="velocity">Velocity representing desired shuttle travel direction</param>
    /// <param name="receiver">The shuttle's RiverFlowReceiverComponent</param>
    /// <returns></returns>
    public float ObtainVelocityModifier(EntityUid shuttleUid, Vector2 velocity, RiverFlowReceiverComponent receiver)
    {
        var velocityMod = 1.0f;

        if (velocity.Length() != 0f)
        {
            var nodeQuery = GetEntityQuery<RiverNodeComponent>();
            var riverBoost = 1f;
            var riverSlowdown = 1f;

            // Collate data for the final river flow effect.
            foreach (var entity in receiver.InfluencingNodes)
            {
                if (!nodeQuery.TryGetComponent(entity, out var node))
                {
                    continue;
                }
                foreach (var segment in node.NextNodes)
                {
                    var nextNode = GetEntity(segment);
                    if (!TryComp<RiverNodeComponent>(nextNode, out var nextComp))
                    {
                        continue;
                    }
                    // Acquire prerequisite variables.
                    var shuttleLocation = _transform.GetWorldPosition(shuttleUid);
                    var nodeLocation = _transform.GetWorldPosition(entity);
                    var nextNodeLocation = _transform.GetWorldPosition(nextNode);

                    var segmentControlMod = node.SegmentControlPointMultiplier[segment];

                    var controlPoint1 = nodeLocation + node.FlowDirection.ToWorldVec() * segmentControlMod;
                    var controlPoint2 = nextNodeLocation + -nextComp.FlowDirection.ToWorldVec() * segmentControlMod;
                    var distanceToRiver = CubicDistanceToBezier(shuttleLocation, nodeLocation, controlPoint1, controlPoint2, nextNodeLocation, out var closestPoint, out var distAlongCurve, SegmentResolution);
                    var flowDirection = Vector2.Normalize(CalculateBezierTangent(nodeLocation, controlPoint1, controlPoint2, nextNodeLocation, distAlongCurve));
                    var distanceMod = 1.0f;

                    // Calculates the modifier for being away from the river segment. Further from the centre of the curve is a less intense modifier.
                    if (node.NodeRange != 0f && distanceToRiver < node.NodeRange)
                    {
                        distanceMod = 1 - distanceToRiver / node.NodeRange;
                    }
                    else
                    {
                        continue;
                    }

                    // Calculate the difference in direction between the river flow effect and the shuttle's desired travel direction.
                    var flowDiffScalar = Vector2.Dot(velocity.Normalized(), flowDirection);
                    if (flowDiffScalar >= 0) //If going along the flow, stores only the biggest boost modifier.
                    {
                        var tempRiverBoost = MathHelper.Lerp(1f, node.Boost, flowDiffScalar * distanceMod);
                        if (tempRiverBoost > riverBoost)
                        {
                            riverBoost = tempRiverBoost;
                        }
                    }
                    else //If going against the flow, stores only the smallest slowdown modifier.
                    {
                        var tempRiverSlowdown = MathHelper.Lerp(1f, node.SlowdownMultiplier, -flowDiffScalar * distanceMod);

                        if (tempRiverSlowdown < riverSlowdown)
                        {
                            riverSlowdown = tempRiverSlowdown;
                        }
                    }
                }
            }
            //Colate the final velocity modifier.
            velocityMod = riverBoost * riverSlowdown;
        }
        return velocityMod;
    }

    /// <summary>
    /// Acquire the NFRiverConfig data outside of the RiverNodeSystem class.
    /// </summary>
    /// <returns>The component that holds the config data for the Rivers and River Generation.</returns>
    public NFRiverConfigComponent GetRiverConfig()
    {
        return _riverConfigs;
    }

    /// <summary>
    /// Checks if a line and a river segment intersect.
    /// </summary>
    /// <param name="lineStart">The start of the line to be checked</param>
    /// <param name="lineEnd">The end of the line to be checked</param>
    /// <param name="startNode">The segment's node from which the flow originates</param>
    /// <param name="endNode">The segment's node which flows out of the segment</param>
    /// <returns>Returns true if the line intersects the segment, returns false if there is no intersection or there was invalid data</returns>
    public bool CheckRiverSegmentIntersect(Vector2 lineStart, Vector2 lineEnd, EntityUid startNode, EntityUid endNode)
    {
        var startPos = _transform.GetWorldPosition(startNode);
        var endPos = _transform.GetWorldPosition(endNode);

        if (!TryComp<RiverNodeComponent>(startNode, out var startComp) || !TryComp<RiverNodeComponent>(endNode, out var endComp))
        {
            Log.Warning("Failed to retrieve a RiverNodeComponent while attempting to perform CheckRiverSegmentIntersect. Please ensure that all nodes and components are valid.");
            return false; // Can't meaningfully intersect when the component isn't valid, so this should be fine.
        }

        var netEndNode = GetNetEntity(endNode);
        if (!startComp.SegmentControlPointMultiplier.ContainsKey(netEndNode))
        {
            Log.Error("Invalid endNode in CheckSegmentIntersect at Content.Server._NF.River.Systems in class RiverNodeSystem");
            return false;
        }
        var controlPointModifier = startComp.SegmentControlPointMultiplier[netEndNode];
        var controlPoint1 = startPos + startComp.FlowDirection.ToWorldVec() * controlPointModifier;
        var controlPoint2 = endPos + -endComp.FlowDirection.ToWorldVec() * controlPointModifier;

        return CheckRiverSegmentIntersect(lineStart, lineEnd, startPos, controlPoint1, controlPoint2, endPos);
    }

    /// <summary>
    /// Checks if a line and a river segment intersect.
    /// </summary>
    /// <param name="lineStart">The start of the line to be checked</param>
    /// <param name="lineEnd">The end of the line to be checked</param>
    /// <param name="startPoint">The world position of segment's node through which the flow enters the segment</param>
    /// <param name="controlPoint1">The world position of the segment's first control point (That is not the startPoint or endPoint)</param>
    /// <param name="controlPoint2">The world position of the segment's second control point (That is not the startPoint or endPoint)</param>
    /// <param name="endPoint">The world position of the Segment's node from which the flow leaves the segment</param>
    /// <returns>Returns true if the line intersects the segment, returns false if there is no intersection or there was invalid data</returns>
    public bool CheckRiverSegmentIntersect(Vector2 lineStart, Vector2 lineEnd, Vector2 startPoint, Vector2 controlPoint1, Vector2 controlPoint2, Vector2 endPoint)
    {
        var segmentSectionStart = startPoint;
        for (int i = 1; i < SegmentResolution; i++)
        {
            var t = i / (float)(SegmentResolution - 1);
            var segmentSectionEnd = CalculatePointOnBezier(startPoint, controlPoint1, controlPoint2, endPoint, t);
            if (CheckLineSegmentIntersect(lineStart, lineEnd, segmentSectionStart, segmentSectionEnd))
            {
                return true;
            }
            segmentSectionStart = segmentSectionEnd;
        }
        return false;
    }
}

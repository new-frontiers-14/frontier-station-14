using Content.Client._NF.River.Components;
using Content.Shared._NF.River;
using Content.Shared._NF.River.Components;
using Content.Shared._NF.River.Events;
using Robust.Client.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.GameStates;
using System.Numerics;

namespace Content.Client._NF.River;

public sealed partial class RiverNodeSystem : SharedRiverNodeSystem
{
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public readonly Dictionary<EntityUid, Vector2[]> MeshData = new();
    public readonly Dictionary<EntityUid, Vector2[]> LineData = new();
    private List<EntityUid> _notReadyList = new();
    private RiverClientConfig _riverConfigs = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeCvars();
        SubscribeLocalEvent<RiverNodeComponent, ComponentHandleState>(OnNodeHandleState);
        SubscribeLocalEvent<RiverNodeComponent, ComponentStartup>(OnRiverNodeStartup);
        SubscribeNetworkEvent<TransferRiverConfigEvent>(OnConfigTransfer);

#if DEBUG
        _riverConfigs = new RiverClientConfig(true);
#endif
    }

    /// <summary>
    /// When a RiverNodeComponent starts, this function attempts to update adjacent that are running and active.
    /// This is one of several measures to ensure rivers draw correctly.
    /// </summary>
    /// <param name="uid">The river node</param>
    /// <param name="component">The component of the river node</param>
    /// <param name="args">The Event Arguments</param>
    private void OnRiverNodeStartup(EntityUid uid, RiverNodeComponent component, ComponentStartup args)
    {
        if (!_riverConfigs.UseSpaceRivers)
        {
            return;
        }
        List<EntityUid> updateNode = new();
        var adjacentNodes = GetEntityList(component.NextNodes);
        adjacentNodes.AddRange(GetEntityList(component.PriorNodes));
        foreach (var node in adjacentNodes)
        {
            if (!TryComp<RiverNodeComponent>(node, out var adjComp))
            {
                continue;
            }
            if (adjComp.LifeStage == ComponentLifeStage.Running)
            {
                updateNode.Add(node);
            }
            else if (adjComp.LifeStage < ComponentLifeStage.Running)
            {
                _notReadyList.Add(node);
            }
        }
        updateNode.Add(uid);
        UpdateSelectNodes(updateNode);
    }

    /// <summary>
    /// Handles receiving the River Config data.
    /// </summary>
    /// <param name="args">The event arguments</param>
    private void OnConfigTransfer(TransferRiverConfigEvent args)
    {
        _riverConfigs = args.RiverConfig;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (!_riverConfigs.UseSpaceRivers)
        {
            return;
        }
        //Check if the components are running yet.
        List<EntityUid> toRemove = new();
        bool entityUpdated = false;
        foreach (var entity in _notReadyList)
        {
            if (!TryComp<RiverNodeComponent>(entity, out var comp))
            {
                continue;
            }
            if (comp.LifeStage == ComponentLifeStage.Running)
            {
                toRemove.Add(entity);
                entityUpdated = true;
            }
        }
        foreach (var entity in toRemove)
        {
            _notReadyList.Remove(entity);
        }

        //Update the nodes that have clientside Entities now.
        if (entityUpdated)
        {
            UpdateSelectNodes(toRemove);
        }
    }

    /// <summary>
    /// Manual networking, ensures that the clients receive the right data from the server.
    /// </summary>
    /// <param name="entity">The node that has been updated</param>
    /// <param name="comp">The component of the updated node</param>
    /// <param name="args">The event arguments</param>
    private void OnNodeHandleState(EntityUid entity, RiverNodeComponent comp, ref ComponentHandleState args)
    {
        if (args.Current is not RiverNodeComponentState state)
        {
            return;
        }
        comp.Location = state.Location;
        comp.NextNodes = state.NextNodes;
        comp.SegmentControlPointMultiplier = state.SegmentControlPointMultiplier;
        comp.PriorNodes = state.PriorNodes;
        comp.FlowDirection = state.FlowDirection;
        comp.NodeRange = state.NodeRange;
        comp.LockFlowDirection = state.LockFlowDirection;

        List<EntityUid> nodeToUpdate = new();
        nodeToUpdate.Add(entity);
        UpdateSelectNodes(nodeToUpdate);
    }

    /// <summary>
    /// Updates the meshes and line-data of all river nodes.
    /// </summary>
    private void UpdateAllNodes()
    {
        MeshData.Clear();
        LineData.Clear();
        var nodeEnumerator = EntityQueryEnumerator<RiverNodeComponent>();
        while (nodeEnumerator.MoveNext(out var node, out var comp))
        {
            UpdateRiverSegmentMesh(node, SegmentRenderResolution);
            UpdateRiverBoundingBox(node);
        }
        nodeEnumerator.Dispose();
    }

    /// <summary>
    /// Updates the mesh and line data of a select number of nodes and their Prior Nodes
    /// </summary>
    /// <param name="nodes">The nodes whose mesh and line data should be updated</param>
    private void UpdateSelectNodes(List<EntityUid> nodes)
    {
        foreach (var node in nodes)
        {
            UpdateRiverSegmentMesh(node, SegmentRenderResolution);
            UpdateRiverBoundingBox(node);
            if (!TryComp<RiverNodeComponent>(node, out var comp))
            {
                continue;
            }
            foreach (var priorNode in GetPriorNodes(comp))
            {
                UpdateRiverSegmentMesh(priorNode, SegmentRenderResolution);
                UpdateRiverBoundingBox(priorNode);
            }
        }
    }

    /// <summary>
    /// Allows the node enumerator to be acquired by classes that cannot acquire it themselves.
    /// </summary>
    /// <returns>The River Node enumerator.</returns>
    public EntityQueryEnumerator<RiverNodeComponent> GetNodeEnumerator()
    {
        return EntityQueryEnumerator<RiverNodeComponent>();
    }

    /// <summary>
    /// Retrieves a list of local Entity IDs of the river nodes that the given node flows into.
    /// </summary>
    /// <param name="node">The component of the node whose NextNodes are to be retrieved</param>
    /// <returns>A localised list of the NextNodes.</returns>
    public List<EntityUid> GetNextNodes(RiverNodeComponent node)
    {
        return GetEntityList(node.NextNodes);
    }

    /// <summary>
    /// Retrieves a list of local Entity IDs of the river nodes that the given node flows out of.
    /// </summary>
    /// <param name="node">The component of the node whose PriorNodes are to be retrieved</param>
    /// <returns>A localised list of the PriorNodes.</returns>
    public List<EntityUid> GetPriorNodes(RiverNodeComponent node)
    {
        return GetEntityList(node.PriorNodes);
    }

    /// <summary>
    /// Allows methods to cleanly access the river configuration data.
    /// </summary>
    /// <returns>The river config data</returns>
    public RiverClientConfig GetRiverConfig()
    {
        return _riverConfigs;
    }

    /// <summary>
    /// Calculates and assigns the bounding box(es) of a node.
    /// </summary>
    /// <param name="entryNode">The node whose bounding boxes are to be updated</param>
    /// <returns>Currently only returns false if no valid RiverNodeComponent was found</returns>
    public bool UpdateRiverBoundingBox(EntityUid entryNode)
    {
        if (!TryComp<RiverNodeComponent>(entryNode, out var entryComp))
        {
            return false;
        }
        if (entryComp.NextNodes.Count == 0)
        {
            return true; //Nothing went wrong, the river just has no connected nodes.
        }
        var result = false;
        var nextNodes = GetNextNodes(entryComp);
        foreach (var endNode in nextNodes)
        {
            if (endNode == EntityUid.Invalid || !TryComp<RiverNodeComponent>(endNode, out var endComp))
            {
                continue;
            }
            result = true;
            //Check for culling, makes a bounding box around the segment, and checks if it intersects the viewport.
            //TODO: Figure out a tighter fit, less naive.
            var entryXForm = entryComp.Location;
            var exitXForm = _transform.GetWorldPosition(endNode);

            var segmentControlMod = entryComp.SegmentControlPointMultiplier[GetNetEntity(endNode)];

            var control1XForm = entryXForm + entryComp.FlowDirection.ToWorldVec() * segmentControlMod;
            var control2XForm = entryXForm + -endComp.FlowDirection.ToWorldVec() * segmentControlMod;
            var centrePoint = (entryXForm + control1XForm + control2XForm + exitXForm) / 4f;

            var maxX = MathF.Max(MathF.Max(entryXForm.X, control1XForm.X), MathF.Max(control2XForm.X, exitXForm.X)) + entryComp.NodeRange;
            var maxY = MathF.Max(MathF.Max(entryXForm.Y, control1XForm.Y), MathF.Max(control2XForm.Y, exitXForm.Y)) + entryComp.NodeRange;
            var minX = MathF.Min(MathF.Min(entryXForm.X, control1XForm.X), MathF.Min(control2XForm.X, exitXForm.X)) - entryComp.NodeRange;
            var minY = MathF.Min(MathF.Min(entryXForm.Y, control1XForm.Y), MathF.Min(control2XForm.Y, exitXForm.Y)) - entryComp.NodeRange;

            var boxHeight = maxY - minY;
            var boxWidth = maxX - minX;
            var boxSize = new Vector2(boxWidth, boxHeight);

            var boundingBox = Box2.CenteredAround(centrePoint, boxSize);
            if (!entryComp.BoundingBoxes.TryAdd(endNode, boundingBox))
            {
                entryComp.BoundingBoxes[endNode] = boundingBox;
            }
        }
        return result;
    }

    /// <summary>
    /// Creates a span of dashed lines. A partial copy of the a similar function that immediately draws a dotted line.
    /// This variant allows further manipulation afterwards so that the lines can be packaged together for more efficient draw calls.
    /// </summary>
    /// <param name="lineArray">The lines that are to be dashed</param>
    /// <param name="offset">How far down the line the dashed lines are supposed to begin</param>
    /// <param name="dashSize">The length of the dashes</param>
    /// <param name="gapSize">The length of the gaps</param>
    /// <returns>Returns a span of dashed lines.</returns>
    public Vector2[] CreateDottedLineSpan(Vector2[] lineArray, float offset = 0f, float dashSize = 8f, float gapSize = 2f)
    {

        List<Vector2> lines = new();
        for (var i = 1; i < lineArray.Length; i += 2)
        {
            var from = lineArray[i - 1];
            var to = lineArray[i];
            var lineVector = to - from;

            // No drawing for you.
            if (lineVector.LengthSquared() < 10f * float.Epsilon)
                return Array.Empty<Vector2>();

            var lineAndGap = gapSize + dashSize;
            float maxLength;
            // Minimum distance.
            if (lineVector.Length() < lineAndGap)
            {
                maxLength = lineAndGap;
            }
            else
            {
                maxLength = lineVector.Length();
            }
            var normalizedLine = lineVector.Normalized();
            var dashVector = normalizedLine * dashSize;
            var gapVector = normalizedLine * gapSize;

            var position = from;
            offset %= (dashSize + gapSize);
            var length = offset;
            var dashLength = dashSize;

            // If offset is less than gap size then start with a gap
            // otherwise start with a partial line
            if (offset > 0f)
            {
                if (offset < gapSize)
                {
                    position += normalizedLine * offset;
                    length += offset;
                }
                else
                {
                    dashLength = (offset - gapSize);
                }
            }
            var sanityCheck = 100;
            while (length < maxLength)
            {
                lines.Add(position);

                position += normalizedLine * dashLength;
                var lengthFromStart = (position - from).Length();

                // if over length then cap the thing.
                if (lengthFromStart > maxLength)
                {
                    position = to;
                }

                lines.Add(position);
                dashLength = dashVector.Length();
                position += gapVector;
                length = (position - from).Length();
                if (sanityCheck <= 0)
                {
                    break;
                }
                sanityCheck--;
            }

        }
        return lines.ToArray();
    }

    /// <summary>
    /// Creates a Triangle List for the river segment
    /// </summary>
    /// <param name="entryNode">The node which indicates the entry of the segment.</param>
    /// <param name="resolution">The amount of segments the river segment(s) should be divided in for the mesh</param>
    /// <returns>true if successful, false if failed</returns>
    public bool UpdateRiverSegmentMesh(EntityUid entryNode, int resolution)
    {
        if (!TryComp<RiverNodeComponent>(entryNode, out var nodeComp))
        {
            return false;
        }
        if (nodeComp.LifeStage != ComponentLifeStage.Running)
        {
            _notReadyList.Add(entryNode);
            return false;
        }
        List<Vector2> mesh = new();
        List<Vector2> lines = new();
        foreach (var node in nodeComp.NextNodes)
        {
            var nextNode = GetEntity(node);
            if (!TryComp<RiverNodeComponent>(nextNode, out var nextComp))
            {
                continue;
            }
            if (nextComp.LifeStage != ComponentLifeStage.Running)
            {
                _notReadyList.Add(nextNode);
                continue;
            }
            CreateSegmentMesh(entryNode, nodeComp, nextNode, nextComp, resolution, out var segmentMesh, out var segmentLines);
            mesh.AddRange(segmentMesh);
            lines.AddRange(segmentLines);
        }

        if (nodeComp.PriorNodes.Count == 0 || nodeComp.NextNodes.Count == 0)
        {
            var capMesh = CreateEndCap(entryNode, nodeComp, resolution);
            mesh.AddRange(capMesh);
        }

        if (!MeshData.TryAdd(entryNode, mesh.ToArray()))
        {
            MeshData[entryNode] = mesh.ToArray();
        }
        if (!LineData.TryAdd(entryNode, lines.ToArray()))
        {
            LineData[entryNode] = lines.ToArray();
        }

        return true;
    }

    /// <summary>
    /// Creates a semi-circular end cap for either or both ends of a Node that does not have connected rivers to it.
    /// </summary>
    /// <param name="nodeUid">The node whose end cap(s) need to be created</param>
    /// <param name="nodeComp">The component of the river node</param>
    /// <param name="resolution">The amount of triangles to be made per semi-circle</param>
    /// <returns>A list of vertices which form a triangle-list for drawing.</returns>
    private List<Vector2> CreateEndCap(EntityUid nodeUid, RiverNodeComponent nodeComp, int resolution)
    {
        List<Vector2> capMesh = new();
        var nodePos = _transform.GetWorldPosition(nodeUid);
        var tangent = nodeComp.FlowDirection;
        var normal = tangent + Angle.FromDegrees(90d);
        var nodeRange = nodeComp.NodeRange;

        var segmentAngle = Angle.FromDegrees(180d / (double)resolution);
        // Foreward cap
        if (nodeComp.NextNodes.Count == 0)
        {
            var priorVertex = normal.ToWorldVec() * nodeRange + nodePos;
            for (var i = 1; i <= resolution; i++)
            {
                var nextVertex = (normal - segmentAngle * i).ToWorldVec() * nodeRange + nodePos;
                capMesh.Add(nodePos);
                capMesh.Add(priorVertex);
                capMesh.Add(nextVertex);
                priorVertex = nextVertex;
            }
        }

        // Backward cap
        if (nodeComp.PriorNodes.Count == 0)
        {
            var priorVertex = normal.ToWorldVec() * nodeRange + nodePos;
            for (var i = 1; i <= resolution; i++)
            {
                var nextVertex = (normal + segmentAngle * i).ToWorldVec() * nodeRange + nodePos;
                capMesh.Add(nodePos);
                capMesh.Add(priorVertex);
                capMesh.Add(nextVertex);
                priorVertex = nextVertex;
            }
        }

        return capMesh;
    }

    /// <summary>
    /// A method only to be used in UpdateRiverSegmentMesh. Primarily made to make it easier to work on this and parse for myself.
    /// This method handles Mesh-building and updating for a River Segment.
    /// </summary>
    /// <param name="entryNode">The node from which the flow enters</param>
    /// <param name="nodeComp">The RiverNodeComponent of the entryNode</param>
    /// <param name="exitComp">the RiverNodeComponent of the exit node</param>
    /// <param name="resolution">The amount of segments the river segment should be divided in for the mesh</param>
    /// <returns>Whether the method was successful</returns>
    private bool CreateSegmentMesh(EntityUid entryNode, RiverNodeComponent nodeComp, EntityUid exitNode, RiverNodeComponent exitComp, int resolution, out List<Vector2> segmentMesh, out List<Vector2> segmentLines)
    {
        if (resolution < 2) //Safety measure to prevent breaking things. TODO: Ensure a resolution of 2 doesn't break things. (Do not remove TODO until code is finished)
        {
            resolution = 2;
        }
        //There's a lot of mention of "Left" and "Right" in this code... I do not actually know for sure if it *is* left and right, or the other way around.
        List<Vector2> protoMesh = new();
        List<Vector2> protoLines = new();

        var entryPoint = _transform.GetWorldPosition(entryNode);
        var endPoint = _transform.GetWorldPosition(exitNode);

        if (entryPoint == Vector2.Zero || endPoint == Vector2.Zero)
        {
            Log.Error("Rivers going to (0, 0)");
            segmentMesh = new();
            segmentLines = new();
            return false;
        }

        var controlPointMod = nodeComp.SegmentControlPointMultiplier[GetNetEntity(exitNode)];
        var controlPoint1 = entryPoint + nodeComp.FlowDirection.ToWorldVec() * controlPointMod;
        var controlPoint2 = endPoint + -exitComp.FlowDirection.ToWorldVec() * controlPointMod;

        float increment = 1f / resolution;
        for (var i = 0; i < resolution; i++)
        {
            Vector2 point1;
            Vector2 tangent1;
            Vector2 normal1;
            Vector2 point2;
            Vector2 tangent2;
            Vector2 normal2;
            // Figure out the points along the line from which the Vertices will be extruded, as well as their tangents.
            var t1 = i * increment;
            var t2 = (i + 1) * increment;
            if (i == 0)
            {
                point1 = entryPoint;
                point2 = CalculatePointOnBezier(entryPoint, controlPoint1, controlPoint2, endPoint, t2);
                tangent1 = nodeComp.FlowDirection.ToWorldVec();
                tangent2 = CalculateBezierTangent(entryPoint, controlPoint1, controlPoint2, endPoint, t2);
            }
            else if (i == resolution - 1)
            {
                point1 = CalculatePointOnBezier(entryPoint, controlPoint1, controlPoint2, endPoint, t1);
                point2 = endPoint;
                tangent1 = CalculateBezierTangent(entryPoint, controlPoint1, controlPoint2, endPoint, t1);
                tangent2 = exitComp.FlowDirection.ToWorldVec();
            }
            else
            {
                point1 = CalculatePointOnBezier(entryPoint, controlPoint1, controlPoint2, endPoint, t1);
                point2 = CalculatePointOnBezier(entryPoint, controlPoint1, controlPoint2, endPoint, t2);
                tangent1 = CalculateBezierTangent(entryPoint, controlPoint1, controlPoint2, endPoint, t1);
                tangent2 = CalculateBezierTangent(entryPoint, controlPoint1, controlPoint2, endPoint, t2);
            }
            // Find Normals (Left of the tangent)
            normal1 = Vector2.Normalize(new Vector2(-tangent1.Y, tangent1.X));
            normal2 = Vector2.Normalize(new Vector2(-tangent2.Y, tangent2.X));

            //Construct the vertices of a section, extruding along and counter to the normals at the range of the river's influence.
            var right1 = point1 + normal1 * nodeComp.NodeRange;
            var left1 = point1 - normal1 * nodeComp.NodeRange;
            var right2 = point2 + normal2 * nodeComp.NodeRange;
            var left2 = point2 - normal2 * nodeComp.NodeRange;

            //Form the polygons.
            protoMesh.Add(right1);
            protoMesh.Add(left1);
            protoMesh.Add(right2);

            protoMesh.Add(left1);
            protoMesh.Add(right2);
            protoMesh.Add(left2);

            protoLines.Add(point1);
            protoLines.Add(point2);
        }

        segmentLines = protoLines;
        segmentMesh = protoMesh;
        return true;
    }
}


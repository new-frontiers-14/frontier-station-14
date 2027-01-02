using Content.Server._NF.River.Components;
using Content.Shared._NF.River.Components;
using Robust.Shared.Map;
using System.Numerics;

namespace Content.Server._NF.River.Systems;

public partial class RiverNodeSystem
{
    /// <summary>
    /// Calculates angles which forms the outer bounds beyond which no part of the river should generate. This system only takes into account two wells at a time,
    /// and does not account for overlapping angles from other connections.
    /// </summary>
    /// <param name="well1">One of the two wells between which the rivers are to be generated.</param>
    /// <param name="well2">The other of two wells between which the rivers are to be generated.</param>
    /// <param name="well1CCWise">Returns the counter-clockwise (positive) Angle of well 1.</param>
    /// <param name="well1CWise">Returns the clockwise (negative) Angle of well 1.</param>
    /// <param name="well2CCWise">Returns the counter-clockwise (positive) Angle of well 2.</param>
    /// <param name="well2CWise">Returns the clockwise (negative) Angle of well 2.</param>
    /// <returns>Returns true if the action was successful. If false, then all angles returned are at the maximum angle (+/-45 degrees by default).</returns>
    public bool CalculateBoundingAngles(EntityUid well1, EntityUid well2, out Angle well1CCWise, out Angle well1CWise, out Angle well2CCWise, out Angle well2CWise)
    {
        var maxAngle = Angle.FromDegrees(_riverConfigs.ArterialRiverPairMaxBoundingAngle);
        var well1Pos = _transform.GetWorldPosition(well1);
        var well2Pos = _transform.GetWorldPosition(well2);
        var connectionAngle1 = Angle.FromWorldVec(well2Pos - well1Pos);
        var connectionAngle2 = Angle.FromWorldVec(well1Pos - well2Pos);

        well1CCWise = connectionAngle1 + maxAngle;
        well1CWise = connectionAngle1 - maxAngle;
        well2CCWise = connectionAngle2 + maxAngle;
        well2CWise = connectionAngle2 - maxAngle;

        if (!TryComp<RiverWellComponent>(well1, out var comp1) ||
            !TryComp<RiverWellComponent>(well2, out var comp2))
        {
            return false;
        }

        // Checks at what angle the lines from the well1's centre to the arrival and departure nodes are relative to the connection angle, with a max of maxAngles
        // Then assigns those as the boundary angles.
        Vector2 cCWisePos1;
        Vector2 clockWisePos1;
        if (comp1.FlowRotation == Chirality.Clockwise)
        {
            cCWisePos1 = _transform.GetWorldPosition(comp1.Connections[well2].DepartureNode);
            clockWisePos1 = _transform.GetWorldPosition(comp1.Connections[well2].ArrivalNode);
        }
        else
        {
            cCWisePos1 = _transform.GetWorldPosition(comp1.Connections[well2].ArrivalNode);
            clockWisePos1 = _transform.GetWorldPosition(comp1.Connections[well2].DepartureNode);
        }

        var cCWiseAngle1 = Angle.FromWorldVec(cCWisePos1 - well1Pos);
        var clockWiseAngle1 = Angle.FromWorldVec(clockWisePos1 - well1Pos);

        if (Math.Abs(Angle.ShortestDistance(cCWiseAngle1, connectionAngle1)) < maxAngle)
        {
            well1CCWise = cCWiseAngle1;
        }
        if (Math.Abs(Angle.ShortestDistance(clockWiseAngle1, connectionAngle1)) < maxAngle)
        {
            well1CWise = clockWiseAngle1;
        }

        // Checks at what angle the lines from the well2's centre to the arrival and departure nodes are relative to the connection angle, with a max of maxAngle
        // Then assigns those as the boundary angles.
        Vector2 cCWisePos2;
        Vector2 clockWisePos2;
        if (comp2.FlowRotation == Chirality.Clockwise)
        {
            cCWisePos2 = _transform.GetWorldPosition(comp2.Connections[well1].DepartureNode);
            clockWisePos2 = _transform.GetWorldPosition(comp2.Connections[well1].ArrivalNode);
        }
        else
        {
            cCWisePos2 = _transform.GetWorldPosition(comp2.Connections[well1].ArrivalNode);
            clockWisePos2 = _transform.GetWorldPosition(comp2.Connections[well1].DepartureNode);
        }

        var cCWiseAngle2 = Angle.FromWorldVec(cCWisePos2 - well2Pos);
        var clockWiseAngle2 = Angle.FromWorldVec(clockWisePos2 - well2Pos);
        if (Math.Abs(Angle.ShortestDistance(cCWiseAngle2, connectionAngle2)) < maxAngle)
        {
            well2CCWise = cCWiseAngle2;
        }
        if (Math.Abs(Angle.ShortestDistance(clockWiseAngle2, connectionAngle2)) < maxAngle)
        {
            well2CWise = clockWiseAngle2;
        }

        return true;
    }

    /// <summary>
    /// Finds the distance from a point to a boundary angle pair on one side of a pair of connected wells along the normal of said connection.
    /// To find the distances to the boundaries on both sides, this function should be called twice, once for the left side, and ones for the right side.
    /// </summary>
    /// <param name="posAlongConnection">The position whose distance is to be checked</param>
    /// <param name="connectionAngle">The Angle of the end well relative to the start well that's connected to it</param>
    /// <param name="boundaryStart">The point where the boundAngleStart originates from</param>
    /// <param name="boundaryEnd">The point where the boundAngleEnd originates from</param>
    /// <param name="boundAngleStart">The angle of the boundary which comes from the start well</param>
    /// <param name="boundAngleEnd">The angle of the boundary which comes from the end well</param>
    /// <returns>Returns the distance from posAlongConnection, to the nearest angle along the connection-line normal.</returns>
    public static float DistanceToBoundary(Vector2 posAlongConnection, Angle connectionAngle, Vector2 boundaryStart, Vector2 boundaryEnd, Angle boundAngleStart, Angle boundAngleEnd)
    {
        Angle connectionNormal;
        bool leftNormal;
        // Checks if the normal should be left, or right.
        if (Angle.ShortestDistance(connectionAngle, boundAngleStart) > 0d)
        {
            connectionNormal = connectionAngle + Angle.FromDegrees(90d);
            leftNormal = true;
        }
        else
        {
            connectionNormal = connectionAngle - Angle.FromDegrees(90d);
            leftNormal = false;
        }
        connectionNormal = connectionNormal.Reduced();

        // Calculate the distance from the posAlongConnection to the boundAngleStart.
        Angle angleStartTheta = Math.Abs(Angle.ShortestDistance(connectionAngle, boundAngleStart));
        var startToPosAlongConnect = Angle.FromWorldVec(boundaryStart - posAlongConnection);
        Angle angleA = Math.Abs(Angle.ShortestDistance(startToPosAlongConnect, connectionNormal));

        angleA.Reduced();
        Angle angleC;
        if (leftNormal && Angle.ShortestDistance(startToPosAlongConnect, connectionNormal) < 0d)
        {
            angleC = Angle.FromDegrees(90d) - angleStartTheta;
        }
        else if (leftNormal)
        {
            angleC = Angle.FromDegrees(90d) + angleStartTheta;
        }
        else if (Angle.ShortestDistance(startToPosAlongConnect, connectionNormal) < 0d)
        {
            angleC = Angle.FromDegrees(90d) + angleStartTheta;
        }
        else
        {
            angleC = Angle.FromDegrees(90d) - angleStartTheta;
        }
        angleC = Math.Abs(angleC);
        var distanceC = (boundaryStart - posAlongConnection).Length();

        var angleB = Angle.FromDegrees(180d) - angleC - angleA;

        var distanceToStartAngle = Math.Abs(distanceC * Math.Sin(angleB) / Math.Sin(angleC));

        //Doing the same for the end.
        Angle connectionNormalEnd;
        bool leftNormalEnd;
        var endConnectionAngle = connectionAngle.Opposite();
        // Checks if the normal should be left, or right facing.
        if (Angle.ShortestDistance(endConnectionAngle, boundAngleEnd) > 0d)
        {
            connectionNormalEnd = endConnectionAngle + Angle.FromDegrees(90d);
            leftNormalEnd = true;
        }
        else
        {
            connectionNormalEnd = endConnectionAngle - Angle.FromDegrees(90d);
            leftNormalEnd = false;
        }
        connectionNormalEnd = connectionNormalEnd.Reduced();

        // Calculate the distance from the posAlongConnection to the boundAngleEnd.
        Angle angleEndTheta = Math.Abs(Angle.ShortestDistance(endConnectionAngle, boundAngleEnd));
        var endToPosAlongConnect = Angle.FromWorldVec(boundaryEnd - posAlongConnection);
        Angle angleD = Math.Abs(Angle.ShortestDistance(endToPosAlongConnect, connectionNormalEnd));
        Angle angleF;
        if (leftNormalEnd && Angle.ShortestDistance(endToPosAlongConnect, connectionNormalEnd) < 0d)
        {
            angleF = Angle.FromDegrees(90d) - angleEndTheta;
        }
        else if (leftNormalEnd)
        {
            angleF = Angle.FromDegrees(90d) + angleEndTheta;
        }
        else if (Angle.ShortestDistance(endToPosAlongConnect, connectionNormalEnd) < 0d)
        {
            angleF = Angle.FromDegrees(90d) + angleEndTheta;
        }
        else
        {
            angleF = Angle.FromDegrees(90d) - angleEndTheta;
        }

        angleF = Math.Abs(angleF);
        var distanceF = (boundaryEnd - posAlongConnection).Length();

        var angleE = Angle.FromDegrees(180d) - angleF - angleD;

        var distanceToEndAngle = Math.Abs(distanceF * Math.Sin(angleE) / Math.Sin(angleF));

        // Get whichever distance is shortest, as that will be the furthest possible distance from the checked position, without being out of bounds.
        return (float)Math.Min(distanceToStartAngle, distanceToEndAngle);
    }

    /// <summary>
    /// Creates an Arterial river pair between two wells, one river going each way.
    /// It does this by dividing the length between the two wells into a number of segments, it then randomly assigns the distance from the centreline between two
    /// outermost boundaries, after which it smooths out these random values to form smoother but still interesting rivers.
    /// If the wells rotate in opposite directions, a random segment is chosen at which the rivers will cross over.
    /// </summary>
    /// <param name="mapId">The map on which the rivers should be generated</param>
    /// <param name="well1">One of the wells between which the river pair is to generate</param>
    /// <param name="well2">The other of the wells between which the river pair is to generate</param>
    /// <returns></returns>
    public bool CreateConnectingRiverPair(MapId mapId, EntityUid well1, EntityUid well2)
    {
        if (!TryComp<RiverWellComponent>(well1, out var wellComp1) ||
            !TryComp<RiverWellComponent>(well2, out var wellComp2))
        {
            return false;
        }

        var crossRivers = wellComp1.FlowRotation != wellComp2.FlowRotation;
        int crossNode = 0;
        var crossingLength = _riverConfigs.ArterialRiverCrossingLength;

        var nodeRange = _riverConfigs.ArterialRiverExpectedNodeRange + 10f; // the expected Node Range plus a little padding
        var nodeDiameter = nodeRange * 2f;
        var segmentLength = _riverConfigs.RiverSegmentLength;
        var maxSegmentDrift = segmentLength * _riverConfigs.ArterialRiverMaxSegmentDriftModifier; //How much side-to-side offset can there be per segment? This affects the sharpness of the river bends.

        var location1 = _transform.GetWorldPosition(well1);
        var location2 = _transform.GetWorldPosition(well2);


        // These are simple failure states for unappealing river formation. Might want to address this at the root, rather than here.
        if ((location1 - location2).Length() < segmentLength && !crossRivers ||
            (location1 - location2).Length() < segmentLength * 2)
        {
            return false; //Too short.
        }

        if (wellComp1.Connections[well2].ArrivalNode == wellComp1.Connections[well2].DepartureNode ||
            wellComp2.Connections[well1].ArrivalNode == wellComp2.Connections[well1].DepartureNode)
        {
            return false; //Arrival and departure nodes should never be the same.
        }

        var arrival1 = _transform.GetWorldPosition(wellComp1.Connections[well2].ArrivalNode);
        var departure1 = _transform.GetWorldPosition(wellComp1.Connections[well2].DepartureNode);

        var arrival2 = _transform.GetWorldPosition(wellComp2.Connections[well1].ArrivalNode);
        var departure2 = _transform.GetWorldPosition(wellComp2.Connections[well1].DepartureNode);

        Vector2 left1;
        Vector2 left2;
        Vector2 right1;
        Vector2 right2;

        if (wellComp1.FlowRotation == Chirality.Clockwise)
        {
            left1 = departure1;
            right1 = arrival1;
        }
        else
        {
            left1 = arrival1;
            right1 = departure1;
        }

        if (wellComp2.FlowRotation == Chirality.Clockwise)
        {
            left2 = arrival2;
            right2 = departure2;
        }
        else
        {
            left2 = departure2;
            right2 = arrival2;
        }

        CalculateBoundingAngles(well1, well2, out var well1LeftBoundingAngle, out var well1RightBoundingAngle, out var well2RightBoundingAngle, out var well2LeftBoundingAngle);

        var interwellTangent = location2 - location1;
        var interwellDistance = (interwellTangent).Length();
        var interwellNormal = Vector2.Normalize(new Vector2(-interwellTangent.Y, interwellTangent.X));
        var scalar1 = MathF.Max(Vector2.Dot(left1 - location1, interwellTangent.Normalized()), Vector2.Dot(right1 - location1, interwellTangent.Normalized()));
        var scalar2 = MathF.Max(Vector2.Dot(left2 - location2, -interwellTangent.Normalized()), Vector2.Dot(right2 - location2, -interwellTangent.Normalized()));
        var mid1 = location1 + interwellTangent.Normalized() * scalar1;
        var mid2 = location2 + -interwellTangent.Normalized() * scalar2;

        int nodeAmount = (int)(interwellDistance / segmentLength + 0.5f); // Rounding rather than truncating.
        if (!crossRivers && nodeAmount < 2)
        {
            nodeAmount = 2;
        }
        else if (crossRivers && nodeAmount < 3)
        {
            nodeAmount = 3;
            segmentLength = (interwellDistance - wellComp1.Radius - wellComp2.Radius) * 0.5f;
            crossNode = 1;
        }
        else if (crossRivers && nodeAmount == 3)
        {
            crossNode = 1;
        }

        var leftSidePoints = new Vector2[nodeAmount];
        var rightSidePoints = new Vector2[nodeAmount];

        var maxLeftDistances = new float[nodeAmount];
        var maxRightDistances = new float[nodeAmount];

        var leftOffsets = new float[nodeAmount];
        var rightOffsets = new float[nodeAmount];

        var lastNodeIndex = nodeAmount - 1;
        float nodeDivisor = 1f / (float)lastNodeIndex; // Multiply by index to get the correct node percentage. Then Lerp when relevant to get the right index position.
        // lastNodeIndex - index to get river2To1 nodes when building the rivers parallel.

        // Create boundaries.
        for (int i = 0; i < nodeAmount; i++)
        {
            var midPoint = Vector2.Lerp(mid1, mid2, nodeDivisor * i);
            var leftPoint = Vector2.Lerp(left1, left2, nodeDivisor * i);
            var rightPoint = Vector2.Lerp(right1, right2, nodeDivisor * i);
            maxLeftDistances[i] = MathF.Max(DistanceToBoundary(midPoint, Angle.FromWorldVec(interwellTangent), left1, left2, well1LeftBoundingAngle, well2LeftBoundingAngle) - nodeRange, nodeRange);
            maxRightDistances[i] = MathF.Max(DistanceToBoundary(midPoint, Angle.FromWorldVec(interwellTangent), right1, right2, well1RightBoundingAngle, well2RightBoundingAngle) - nodeRange, nodeRange);

            // Pinch in the edges to make rivers leave the well nicer.
            if (i == 1 || i == lastNodeIndex - 1)
            {
                maxLeftDistances[i] *= 0.5f;
                maxRightDistances[i] *= 0.5f;
            }
        }

        // Adjust boundaries to account for maxSegmentDrift and assign random points.
        for (int i = 0; i < nodeAmount; i++)
        {
            // Adjust boundaries
            int pinchStartIndex = 1;
            int pinchEndIndex = lastNodeIndex - 1;
            if (i > pinchStartIndex && i < pinchEndIndex)
            {
                var interPinchCount = i - 1;
                var reverseCountMod = pinchEndIndex - 1;

                var maxLeftDivergenceFromStart = interPinchCount * maxSegmentDrift + maxLeftDistances[pinchStartIndex];
                var maxLeftDivergenceFromEnd = (reverseCountMod - interPinchCount) * maxSegmentDrift + maxLeftDistances[pinchEndIndex];
                var maxRightDivergenceFromStart = interPinchCount * maxSegmentDrift + maxRightDistances[pinchStartIndex];
                var maxRightDivergenceFromEnd = (reverseCountMod - interPinchCount) * maxSegmentDrift + maxRightDistances[pinchEndIndex];

                var maxLeftDivergence = MathF.Min(maxLeftDivergenceFromStart, maxLeftDivergenceFromEnd);
                var maxRightDivergence = MathF.Min(maxRightDivergenceFromStart, maxRightDivergenceFromEnd);

                maxLeftDistances[i] = MathF.Min(maxLeftDistances[i], maxLeftDivergence);
                maxRightDistances[i] = MathF.Min(maxRightDistances[i], maxRightDivergence);
            }

            // Assign random points
            var randomOffset1 = _random.NextFloat(-maxRightDistances[i], maxLeftDistances[i]);
            var randomOffset2 = _random.NextFloat(-maxRightDistances[i], maxLeftDistances[i]);
            var leftOffset = MathF.Max(randomOffset1, randomOffset2);
            var rightOffset = MathF.Min(randomOffset1, randomOffset2);

            // Ensure they're not too close.
            if (MathF.Abs(leftOffset - rightOffset) < nodeDiameter)
            {
                if (leftOffset + nodeRange < maxLeftDistances[i])
                {
                    leftOffset += nodeRange;
                }
                else
                {
                    rightOffset -= nodeRange;
                }

                if (rightOffset - nodeRange > -maxRightDistances[i])
                {
                    rightOffset -= nodeRange;
                }
                else
                {
                    leftOffset += nodeRange;
                }
            }

            if (leftOffset < rightOffset + nodeDiameter)
            {
                if (leftOffset < 0f)
                {
                    leftOffset += nodeDiameter;
                }
                else
                {
                    rightOffset -= nodeDiameter;
                }
            }
            leftOffsets[i] = leftOffset;
            rightOffsets[i] = rightOffset;
        }

        leftSidePoints[0] = left1;
        leftSidePoints[lastNodeIndex] = left2;

        rightSidePoints[0] = right1;
        rightSidePoints[lastNodeIndex] = right2;

        // Won't be 100% accurate, but close enough.
        leftOffsets[0] = (mid1 - left1).Length();
        rightOffsets[0] = -(mid1 - right1).Length();
        leftOffsets[lastNodeIndex] = (mid2 - left2).Length();
        rightOffsets[lastNodeIndex] = -(mid2 - right2).Length();

        // Math such that the further from the interwell tangent the angle is, the smaller the offset.

        if (crossRivers)
        {
            if (nodeAmount > 3)
            {
                if (nodeAmount > 5)
                {
                    crossNode = _random.Next(2, lastNodeIndex - 1);
                }
                else
                {
                    crossNode = _random.Next(1, lastNodeIndex);
                }
            }
            maxLeftDistances[crossNode] = MathF.Min(maxLeftDistances[crossNode - 1], maxLeftDistances[crossNode + 1]);
            maxRightDistances[crossNode] = MathF.Min(maxRightDistances[crossNode - 1], maxRightDistances[crossNode + 1]);

            var halfCrossLength = crossingLength * 0.5f;

            // Set the crossing point.
            var crossMiddleOffset = _random.NextFloat((-maxRightDistances[crossNode] + halfCrossLength) * 0.7f, (maxLeftDistances[crossNode] - halfCrossLength) * 0.7f);
            leftOffsets[crossNode] = crossMiddleOffset + halfCrossLength;
            rightOffsets[crossNode] = crossMiddleOffset - halfCrossLength;

            // Set the adjacent points.
            leftOffsets[crossNode - 1] = _random.NextFloat(leftOffsets[crossNode], MathF.Min(leftOffsets[crossNode] + maxSegmentDrift, maxLeftDistances[crossNode - 1]));
            leftOffsets[crossNode + 1] = _random.NextFloat(leftOffsets[crossNode], MathF.Min(leftOffsets[crossNode] + maxSegmentDrift, maxLeftDistances[crossNode + 1]));

            rightOffsets[crossNode - 1] = _random.NextFloat(rightOffsets[crossNode], MathF.Max(rightOffsets[crossNode] - maxSegmentDrift, -maxRightDistances[crossNode - 1]));
            rightOffsets[crossNode + 1] = _random.NextFloat(rightOffsets[crossNode], MathF.Max(rightOffsets[crossNode] - maxSegmentDrift, -maxRightDistances[crossNode + 1]));
        }

        int midIndex = (int)(nodeAmount * 0.5f);
        int forwardIterator = Math.Max(midIndex + 1, 1);
        int backwardIterator = Math.Min(midIndex, lastNodeIndex - 1);

        if (crossRivers)
        {
            forwardIterator = crossNode + 2; //No need to handle the crossNode, or its next neighbour.
            backwardIterator = crossNode - 2; //No need to handle the crossNode or its prior neighbour.
        }

        while (forwardIterator < lastNodeIndex || backwardIterator > 0)
        {
            if (forwardIterator < lastNodeIndex)
            {
                var priorIndex = forwardIterator - 1;

                if (maxLeftDistances[forwardIterator] - -maxRightDistances[forwardIterator] <= nodeDiameter)
                {
                    leftOffsets[forwardIterator] = maxLeftDistances[forwardIterator];
                    rightOffsets[forwardIterator] = -maxRightDistances[forwardIterator];
                }
                else
                {
                    float nearLeft;
                    float farLeft;
                    float nearRight;
                    float farRight;

                    var rightBoundaryLimit = MathF.Max(-maxRightDistances[forwardIterator] + nodeDiameter, MathF.Min(rightOffsets[priorIndex], maxLeftDistances[forwardIterator] - nodeDiameter)); // Things are getting too close to eachother when min is higher than max.
                    var leftBoundaryLimit = MathF.Min(maxLeftDistances[forwardIterator] - nodeDiameter, MathF.Max(leftOffsets[priorIndex], -maxRightDistances[forwardIterator] + nodeDiameter));
                    float midBoundaryOffset;
                    if (rightBoundaryLimit > leftBoundaryLimit)
                    {
                        var boundaryMiddle = (rightBoundaryLimit + leftBoundaryLimit) * 0.5f;
                        nearLeft = boundaryMiddle + nodeRange;
                        nearRight = boundaryMiddle - nodeRange;
                    }
                    else
                    {
                        midBoundaryOffset = _random.NextFloat(rightBoundaryLimit, leftBoundaryLimit);

                        nearLeft = MathF.Max(leftOffsets[priorIndex] - maxSegmentDrift, midBoundaryOffset + nodeRange);
                        nearRight = MathF.Min(rightOffsets[priorIndex] + maxSegmentDrift, midBoundaryOffset - nodeRange);
                    }

                    farLeft = MathF.Min(leftOffsets[priorIndex] + maxSegmentDrift, maxLeftDistances[forwardIterator]);
                    farRight = MathF.Max(rightOffsets[priorIndex] - maxSegmentDrift, -maxRightDistances[forwardIterator]);

                    leftOffsets[forwardIterator] = _random.NextFloat(nearLeft, farLeft);
                    rightOffsets[forwardIterator] = _random.NextFloat(farRight, nearRight);
                }

            }
            if (backwardIterator > 0)
            {
                var priorIndex = backwardIterator + 1;

                if (maxLeftDistances[backwardIterator] - -maxRightDistances[backwardIterator] <= nodeDiameter)
                {
                    leftOffsets[backwardIterator] = maxLeftDistances[backwardIterator];
                    rightOffsets[backwardIterator] = -maxRightDistances[backwardIterator];
                }
                else
                {
                    float nearLeft;
                    float farLeft;
                    float nearRight;
                    float farRight;

                    var rightBoundaryLimit = MathF.Max(-maxRightDistances[backwardIterator] + nodeDiameter, MathF.Min(rightOffsets[priorIndex], maxLeftDistances[backwardIterator] - nodeDiameter)); // Things are getting too close to eachother when min is higher than max.
                    var leftBoundaryLimit = MathF.Min(maxLeftDistances[backwardIterator] - nodeDiameter, MathF.Max(leftOffsets[priorIndex], -maxRightDistances[backwardIterator] + nodeDiameter));
                    float midBoundaryOffset;
                    if (rightBoundaryLimit > leftBoundaryLimit)
                    {
                        var boundaryMiddle = (rightBoundaryLimit + leftBoundaryLimit) * 0.5f;
                        nearLeft = boundaryMiddle + nodeRange;
                        nearRight = boundaryMiddle - nodeRange;
                    }
                    else
                    {
                        midBoundaryOffset = _random.NextFloat(rightBoundaryLimit, leftBoundaryLimit);

                        nearLeft = MathF.Max(leftOffsets[priorIndex] - maxSegmentDrift, midBoundaryOffset + nodeRange);
                        nearRight = MathF.Min(rightOffsets[priorIndex] + maxSegmentDrift, midBoundaryOffset - nodeRange);
                    }

                    farLeft = MathF.Min(leftOffsets[priorIndex] + maxSegmentDrift, maxLeftDistances[backwardIterator]);
                    farRight = MathF.Max(rightOffsets[priorIndex] - maxSegmentDrift, -maxRightDistances[backwardIterator]);

                    leftOffsets[backwardIterator] = _random.NextFloat(nearLeft, farLeft);
                    rightOffsets[backwardIterator] = _random.NextFloat(farRight, nearRight);
                }
            }

            forwardIterator++;
            backwardIterator--;
        }

        for (int i = 1; i < lastNodeIndex; i++)
        {
            var midNode = Vector2.Lerp(mid1, mid2, i * nodeDivisor);
            var leftNode = Vector2.Lerp(left1, left2, i * nodeDivisor);
            var rightNode = Vector2.Lerp(right1, right2, i * nodeDivisor);

            leftSidePoints[i] = midNode + interwellNormal * leftOffsets[i];
            rightSidePoints[i] = midNode + interwellNormal * rightOffsets[i];
        }


        List<Vector2> river1To2 = new();
        List<Vector2> river2To1 = new();
        for (int i = 0; i < nodeAmount; i++)
        {
            if (wellComp1.FlowRotation == Chirality.Clockwise)
            {
                if (!crossRivers || i < crossNode)
                {
                    river1To2.Add(leftSidePoints[i]);

                    river2To1.Insert(0, rightSidePoints[i]);
                }
                else if (i == crossNode)
                {
                    river1To2.Add(leftSidePoints[i]);
                    river1To2.Add(rightSidePoints[i]);

                    river2To1.Insert(0, rightSidePoints[i]);
                    river2To1.Insert(0, leftSidePoints[i]);
                }
                else
                {
                    river1To2.Add(rightSidePoints[i]);

                    river2To1.Insert(0, leftSidePoints[i]);
                }
            }
            else
            {
                if (!crossRivers || i < crossNode)
                {
                    river1To2.Add(rightSidePoints[i]);

                    river2To1.Insert(0, leftSidePoints[i]);
                }
                else if (i == crossNode && crossRivers)
                {
                    river1To2.Add(rightSidePoints[i]);
                    river1To2.Add(leftSidePoints[i]);

                    river2To1.Insert(0, leftSidePoints[i]);
                    river2To1.Insert(0, rightSidePoints[i]);
                }
                else
                {
                    river1To2.Add(leftSidePoints[i]);

                    river2To1.Insert(0, rightSidePoints[i]);
                }
            }
        }

        PopulateRiverFromVector2List(mapId, river1To2);
        PopulateRiverFromVector2List(mapId, river2To1);

        return true;
    }

    /// <summary>
    /// Attempts to create a Tributary river from an existing node.
    /// </summary>
    /// <param name="mapId">The map on which the Tributary should generate</param>
    /// <param name="anchorNode">The node to which the tributary should anchor</param>
    /// <param name="minLength">If the tributary is below this length, it will fail to create</param>
    /// <param name="maxLength">The maximum length a Tributary can be, it will attempt to reach this length</param>
    /// <returns>Returns true if the Tributary formed correctly.</returns>
    public bool TryCreateTributary(MapId mapId, EntityUid anchorNode, int minLength = 3, int maxLength = 20)
    {
        var segmentLength = _riverConfigs.RiverSegmentLength;

        List<Vector2> tributaryNodePositions = new();
        var anchorPos = _transform.GetWorldPosition(anchorNode);
        tributaryNodePositions.Add(anchorPos);

        if (!TryComp<RiverNodeComponent>(anchorNode, out var anchorComp))
        {
            return false;
        }
        Angle nextDirection = new();
        Angle minOffsetFromExistingRiver = Angle.FromDegrees(_riverConfigs.TributaryMinAngleFromExistingRiver);
        Angle maxAngle = Angle.FromDegrees(_riverConfigs.TributaryMaxAngle);
        bool outwardFlowing = true;
        if (_random.Next(2) == 1) // Pick a random direction.
        {
            // Forward
            if (anchorComp.NextNodes.Count != 0)
            {
                var nextNodePos = _transform.GetWorldPosition(GetEntity(anchorComp.NextNodes[0]));
                var nextNodeAngle = Angle.FromWorldVec(nextNodePos - anchorPos);
                var nextAngleOffFlow = Angle.ShortestDistance(anchorComp.FlowDirection, nextNodeAngle);

                if (nextAngleOffFlow > 0)
                {
                    nextDirection = anchorComp.FlowDirection + _random.NextAngle(-maxAngle, nextAngleOffFlow - minOffsetFromExistingRiver);
                }
                else
                {
                    nextDirection = anchorComp.FlowDirection + _random.NextAngle(nextAngleOffFlow + minOffsetFromExistingRiver, maxAngle);
                }
            }
            else
            {
                nextDirection = anchorComp.FlowDirection + _random.NextAngle(-maxAngle, maxAngle);
            }
        }
        else
        {
            // Backward
            outwardFlowing = false;
            var backwardsFlowAngle = (anchorComp.FlowDirection + Angle.FromDegrees(180d)).Reduced();
            if (anchorComp.PriorNodes.Count != 0)
            {
                var priorNodePos = _transform.GetWorldPosition(GetEntity(anchorComp.PriorNodes[0]));
                var priorNodeAngle = Angle.FromWorldVec(priorNodePos - anchorPos);
                var priorAngleOffFlow = Angle.ShortestDistance(backwardsFlowAngle, priorNodeAngle);

                if (priorAngleOffFlow > 0)
                {
                    nextDirection = backwardsFlowAngle + _random.NextAngle(-maxAngle, priorAngleOffFlow - minOffsetFromExistingRiver);
                }
                else
                {
                    nextDirection = backwardsFlowAngle + _random.NextAngle(priorAngleOffFlow + minOffsetFromExistingRiver, maxAngle);
                }
            }
            else
            {
                nextDirection = backwardsFlowAngle + _random.NextAngle(-maxAngle, maxAngle);
            }
        }

        var currentPoint = anchorPos;
        var nextPoint = currentPoint + nextDirection.ToWorldVec() * segmentLength;

        for (var i = 0; i < maxLength; i++)
        {
            // If the tributary loops in on itself, connect it to itself.
            if (tributaryNodePositions.Count > 2)
            {
                var linked = false;
                for (var j = 1; j < tributaryNodePositions.Count; j++)
                {
                    var nodePos1 = tributaryNodePositions[j - 1];
                    var nodePos2 = tributaryNodePositions[j];
                    if (CheckLineSegmentIntersect(currentPoint, nextPoint, nodePos1, nodePos2))
                    {
                        if (tributaryNodePositions.Count < minLength || tributaryNodePositions.Count < 3)
                        {
                            return false;
                        }
                        var dist = DistanceToLineSegmentSquared(currentPoint, nodePos1, nodePos2, out _, out _);
                        if (outwardFlowing)
                        {
                            if (dist > segmentLength * 0.3f)
                            {
                                var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 2];
                                var headDirApprox = Angle.FromWorldVec(currentPoint - secondToLastPos);
                                var segmentDirApprox = Angle.FromWorldVec(nodePos2 - nodePos1);

                                if (CheckCleanConnect(currentPoint, nodePos2, headDirApprox, segmentDirApprox))
                                {
                                    tributaryNodePositions.Add(nodePos2);
                                }
                                else
                                {
                                    return false;
                                }
                            }
                            else
                            {
                                var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 3];
                                var headPoint = tributaryNodePositions[tributaryNodePositions.Count - 2];
                                var headDirApprox = Angle.FromWorldVec(headPoint - secondToLastPos);
                                var segmentDirApprox = Angle.FromWorldVec(nodePos2 - nodePos1);

                                if (CheckCleanConnect(headPoint, nodePos1, headDirApprox, segmentDirApprox))
                                {
                                    tributaryNodePositions[tributaryNodePositions.Count - 1] = nodePos2;
                                }
                                else
                                {
                                    return false;
                                }
                            }
                        }
                        else
                        {
                            if (dist > segmentLength * 0.3f)
                            {
                                var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 2];
                                var headDirApprox = Angle.FromWorldVec(secondToLastPos - currentPoint);
                                var segmentDirApprox = Angle.FromWorldVec(nodePos1 - nodePos2);

                                if (CheckCleanConnect(nodePos1, currentPoint, segmentDirApprox, headDirApprox))
                                {
                                    tributaryNodePositions.Add(nodePos1);
                                }
                                else
                                {
                                    return false;
                                }
                            }
                            else
                            {
                                var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 3];
                                var headPoint = tributaryNodePositions[tributaryNodePositions.Count - 2];

                                var headDirApprox = Angle.FromWorldVec(secondToLastPos - headPoint);
                                var segmentDirApprox = Angle.FromWorldVec(nodePos1 - nodePos2);

                                if (CheckCleanConnect(nodePos1, headPoint, segmentDirApprox, headDirApprox))
                                {
                                    tributaryNodePositions[tributaryNodePositions.Count - 1] = nodePos1;
                                }
                                else
                                {
                                    return false;
                                }
                            }
                        }
                        linked = true;
                        break;
                    }
                }
                if (linked)
                {
                    break;
                }
            }

            // If the tributary tries to cross an existing river, connect to it instead.
            if (CheckAnyRiverIntersection(currentPoint, nextPoint, out var startNode, out var endNode, out var distance))
            {
                if (tributaryNodePositions.Count < minLength || tributaryNodePositions.Count < 3)
                {
                    return false;
                }
                // Do stuff to connect it and such.
                if (outwardFlowing)
                {
                    var endNodePos = _transform.GetWorldPosition(endNode);
                    if (!TryComp<RiverNodeComponent>(endNode, out var endComp))
                    {
                        return false;
                    }
                    if (distance > segmentLength * 0.3f)
                    {
                        var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 2];
                        var headDirApprox = Angle.FromWorldVec(currentPoint - secondToLastPos);

                        if (CheckCleanConnect(currentPoint, endNodePos, headDirApprox, endComp.FlowDirection))
                        {
                            tributaryNodePositions.Add(endNodePos);
                        }
                        else
                        {
                            return false;
                        }
                    }
                    else
                    {
                        var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 3];
                        var headPoint = tributaryNodePositions[tributaryNodePositions.Count - 2];
                        var headDirApprox = Angle.FromWorldVec(headPoint - secondToLastPos);

                        if (CheckCleanConnect(headPoint, endNodePos, headDirApprox, endComp.FlowDirection))
                        {
                            tributaryNodePositions[tributaryNodePositions.Count - 1] = endNodePos;
                        }
                        else
                        {
                            return false;
                        }
                    }
                }
                else
                {
                    var startNodePos = _transform.GetWorldPosition(startNode);
                    if (!TryComp<RiverNodeComponent>(startNode, out var startComp))
                    {
                        return false;
                    }
                    if (distance > segmentLength * 0.3f)
                    {
                        var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 2];
                        var headDirApprox = Angle.FromWorldVec(secondToLastPos - currentPoint);

                        if (CheckCleanConnect(startNodePos, currentPoint, startComp.FlowDirection, headDirApprox))
                        {
                            tributaryNodePositions.Add(startNodePos);
                        }
                        else
                        {
                            return false;
                        }
                    }
                    else
                    {
                        var secondToLastPos = tributaryNodePositions[tributaryNodePositions.Count - 3];
                        var headPoint = tributaryNodePositions[tributaryNodePositions.Count - 2];
                        var headDirApprox = Angle.FromWorldVec(secondToLastPos - headPoint);

                        if (CheckCleanConnect(startNodePos, headPoint, startComp.FlowDirection, headDirApprox))
                        {
                            tributaryNodePositions[tributaryNodePositions.Count - 1] = startNodePos;
                        }
                        else
                        {
                            return false;
                        }
                    }
                }
                break;
            }
            tributaryNodePositions.Add(nextPoint);
            currentPoint = nextPoint;
            nextDirection += _random.NextAngle(-maxAngle, maxAngle);
            nextDirection.Reduced();
            nextPoint = currentPoint + nextDirection.ToWorldVec() * segmentLength;
        }

        if (!outwardFlowing)
        {
            tributaryNodePositions.Reverse();
        }
        if (tributaryNodePositions.Count < minLength)
        {
            return false;
        }
        PopulateRiverFromVector2List(mapId, tributaryNodePositions);
        return true;
    }

    /// <summary>
    /// Creates and connects nodes along a path constructed from a Vector2 list.
    /// </summary>
    /// <param name="mapId">The map on which the river is to generate</param>
    /// <param name="nodePositions">The list with positions for all the nodes</param>
    /// <param name="entryFlowDirection">If customFlowDirs is true, then this defines what angle the first river node should have</param>
    /// <param name="exitFlowDirection">If customFlowDirs is true, then this defines what angle the last river node should have</param>
    /// <param name="customFlowDirs">If true, then entry and exitFlowDirection are used for defining the in and out angles of the river flows. If false, the angle will be defined by the direction of the next and prior node positions respectively.</param>
    public void PopulateRiverFromVector2List(MapId mapId, List<Vector2> nodePositions, Angle entryFlowDirection = default, Angle exitFlowDirection = default, bool customFlowDirs = false)
    {
        List<EntityUid> nodes1 = new();
        for (var i = 0; i < nodePositions.Count; i++)
        {
            Angle flowDirection;
            var priorNode = EntityUid.Invalid;

            // Handle the flowDirection of this node.
            if (i > 0)
            {
                priorNode = nodes1[i - 1];
                if (i == nodePositions.Count - 1)
                {
                    if (!customFlowDirs)
                    {
                        flowDirection = Angle.FromWorldVec(Vector2.Normalize(nodePositions[i] - nodePositions[i - 1]));
                    }
                    else
                    {
                        flowDirection = exitFlowDirection;
                    }
                }
                else
                {
                    flowDirection = Angle.FromWorldVec(Vector2.Normalize(nodePositions[i + 1] - nodePositions[i - 1]));
                }
            }
            else
            {
                if (!customFlowDirs)
                {
                    flowDirection = Angle.FromWorldVec(Vector2.Normalize(nodePositions[i + 1] - nodePositions[i]));
                }
                else
                {
                    flowDirection = entryFlowDirection;
                }
            }

            var nodeCoord = new MapCoordinates(nodePositions[i], mapId);

            // Check if nodes should be merged with nodes from other rivers.
            var nearbyNodes = _lookup.GetEntitiesInRange<RiverNodeComponent>(nodeCoord, 1f); //We only connect nodes that are on top of eachother.
            var mergeNode = EntityUid.Invalid;
            foreach (EntityUid node in nearbyNodes)
            {
                if (node == priorNode || !TryComp<RiverNodeComponent>(node, out var nearbyComp))
                {
                    continue;
                }
                var nearbyPos = _transform.GetWorldPosition(node);
                if (nearbyPos == nodePositions[i])
                {
                    mergeNode = node;
                }
            }

            if (double.IsNaN(flowDirection))
            {
                Log.Error("flowDirection is NaN!");
            }
            // If relevant, create a new node, and connect nodes to form a river segment.
            if (mergeNode == EntityUid.Invalid)
            {
                var newNode = Spawn(_riverConfigs.RiverNodeType, nodeCoord);

                if (newNode == EntityUid.Invalid || !TryComp<RiverNodeComponent>(newNode, out var newComp))
                {
                    Log.Error("River Node failed to create! Check for invalid RiverNodeType in the YAML files.");
                    continue; //bad
                }
                newComp.FlowDirection = flowDirection;
                mergeNode = newNode;
            }

            if (i > 0)
            {
                ConnectNodes(priorNode, mergeNode);
            }

            nodes1.Add(mergeNode);
        }
    }

    /// <summary>
    /// Connects two river nodes into a segment.
    /// </summary>
    /// <param name="sourceNode">The node via which the flow enters the segment</param>
    /// <param name="endNode">The node from which the flow leaves the segment</param>
    public void ConnectNodes(EntityUid sourceNode, EntityUid endNode)
    {
        if (!TryComp<RiverNodeComponent>(sourceNode, out var sourceComp) ||
            !TryComp<RiverNodeComponent>(endNode, out var endComp))
        {
            return;
        }
        ConnectNodes(sourceNode, sourceComp, endNode, endComp);
    }

    /// <summary>
    /// Connects two river nodes into a segment.
    /// </summary>
    /// <param name="sourceNode">The node via which the flow enters the segment</param>
    /// <param name="sourceComp">The RiverNodeComponent of the sourceNode</param>
    /// <param name="endNode">The node from which the flow leaves the segment</param>
    /// <param name="endComp">The RiverNodeComponent of the endNode</param>
    public void ConnectNodes(EntityUid sourceNode, RiverNodeComponent sourceComp, EntityUid endNode, RiverNodeComponent endComp)
    {
        var sourcePos = _transform.GetWorldPosition(sourceNode);
        var endPos = _transform.GetWorldPosition(endNode);

        var distance = (endPos - sourcePos).Length();

        var netSourceNode = GetNetEntity(sourceNode);
        var netEndNode = GetNetEntity(endNode);

        if (!endComp.PriorNodes.Contains(netSourceNode))
        {
            endComp.PriorNodes.Add(netSourceNode);
        }
        if (!sourceComp.NextNodes.Contains(netEndNode))
        {
            sourceComp.NextNodes.Add(netEndNode);
            sourceComp.SegmentControlPointMultiplier.Add(netEndNode, distance * 0.5f);
        }

        // Base it off the prior one(s) instead?
        if (!sourceComp.LockFlowDirection && sourceComp.NextNodes.Count > 1)
        {
            if (sourceComp.PriorNodes.Count == 1)
            {
                var priorNode = GetEntity(sourceComp.PriorNodes[0]);
                var priorPos = _transform.GetWorldPosition(priorNode);
                sourceComp.FlowDirection = Angle.FromWorldVec(sourcePos - priorPos);
            }
            else
            {
                var nextNodes = GetEntityList(sourceComp.NextNodes);
                Vector2 averageFlowDirection = new();
                foreach (var segment in nextNodes)
                {
                    var nextNodePos = _transform.GetWorldPosition(segment);
                    averageFlowDirection += nextNodePos - sourcePos;
                }
                sourceComp.FlowDirection = Angle.FromWorldVec(averageFlowDirection / sourceComp.NextNodes.Count);
            }
        }

        if (!endComp.LockFlowDirection && endComp.PriorNodes.Count > 1)
        {
            if (endComp.NextNodes.Count == 1)
            {
                var nextNode = GetEntity(endComp.NextNodes[0]);
                var nextPos = _transform.GetWorldPosition(nextNode);
                endComp.FlowDirection = Angle.FromWorldVec(nextPos - endPos);
            }
            else
            {
                var priorNodes = GetEntityList(endComp.PriorNodes);
                Vector2 averageFlowDirection = new();
                foreach (var segment in priorNodes)
                {
                    var priorNodePos = _transform.GetWorldPosition(segment);
                    averageFlowDirection += -(priorNodePos - endPos);
                }
                endComp.FlowDirection = Angle.FromWorldVec(averageFlowDirection / endComp.PriorNodes.Count);
            }
        }

        Dirty(sourceNode, sourceComp);
        Dirty(endNode, endComp);
    }

    /// <summary>
    /// Removes a segment between two nodes, disconnecting them.
    /// </summary>
    /// <param name="node1">One of the nodes to disconnect</param>
    /// <param name="node2">The other of the nodes to disconnect</param>
    public void DisconnectNodes(EntityUid node1, EntityUid node2)
    {
        if (!TryComp<RiverNodeComponent>(node1, out var comp1) ||
            !TryComp<RiverNodeComponent>(node2, out var comp2))
        {
            return;
        }
        DisconnectNodes(GetNetEntity(node1), comp1, GetNetEntity(node2), comp2);
    }

    /// <summary>
    /// Removes a segment between two nodes, disconnecting them.
    /// </summary>
    /// <param name="node1">One of the nodes to disconnect</param>
    /// <param name="comp1">The component of the first node</param>
    /// <param name="node2">The other of the nodes to disconnect</param>
    /// <param name="comp2">The component of the second node</param>
    public void DisconnectNodes(EntityUid node1, RiverNodeComponent comp1, EntityUid node2, RiverNodeComponent comp2)
    {
        DisconnectNodes(GetNetEntity(node1), comp1, GetNetEntity(node2), comp2);
    }

    /// <summary>
    /// Removes a segment between two nodes, disconnecting them.
    /// </summary>
    /// <param name="node1">One of the nodes to disconnect</param>
    /// <param name="comp1">The component of the first node</param>
    /// <param name="node2">The other of the nodes to disconnect</param>
    /// <param name="comp2">The component of the second node</param>
    public void DisconnectNodes(NetEntity node1, RiverNodeComponent comp1, NetEntity node2, RiverNodeComponent comp2)
    {
        comp1.NextNodes.RemoveAll(x => x == node2);
        comp2.NextNodes.RemoveAll(x => x == node1);

        comp1.PriorNodes.RemoveAll(x => x == node2);
        comp2.PriorNodes.RemoveAll(x => x == node1);

        Dirty(GetEntity(node1), comp1);
        Dirty(GetEntity(node2), comp2);
    }

    /// <summary>
    /// Creates a circular river around a location
    /// </summary>
    /// <param name="mapId">The map the well should spawn on</param>
    /// <param name="location">The location around which the well should be centred</param>
    /// <param name="radius">How wide the well should be, measured from centre-point to the middle of the circular rivers</param>
    /// <param name="spin">What direction the well's flow flows.</param>
    public EntityUid CreateWell(MapId mapId, Vector2 location, float radius, Chirality spin)
    {
        var well = Spawn(_riverConfigs.WellType, new MapCoordinates(location, mapId));

        if (well == EntityUid.Invalid || !TryComp<RiverWellComponent>(well, out var wellComp))
        {
            Log.Error("River Well failed to create! Check for Invalid Well Type in the YAML files.");
            return EntityUid.Invalid; // bad
        }
        wellComp.FlowRotation = spin;
        wellComp.Radius = radius;

        var nodeAmount = _riverConfigs.WellNodeAmount;
        var randomRotation = _random.NextAngle();
        double angleDiff = 360 / nodeAmount;
        var nodes = new EntityUid[nodeAmount];
        var components = new RiverNodeComponent[nodeAmount];
        var chiralityMod = 1;
        if (spin == Chirality.Clockwise)
        {
            chiralityMod = -1;
        }
        for (var i = 0; i < nodeAmount; i++)
        {
            var nodeProto = (Angle.FromDegrees(i * angleDiff * chiralityMod) + randomRotation).Reduced();

            var nodePos = location + nodeProto.ToWorldVec() * radius;

            var nodeCoord = new MapCoordinates(nodePos, mapId);

            nodes[i] = Spawn(_riverConfigs.RiverNodeType, nodeCoord);
            if (nodes[i] == EntityUid.Invalid)
            {
                Log.Error("River Node failed to spawn. Make sure the RiverNodeType is correct in the Yaml files.");
                return EntityUid.Invalid;
            }
            wellComp.WellNodes.Add(nodes[i]);

            if (!TryComp<RiverNodeComponent>(nodes[i], out var comp))
            {
                return EntityUid.Invalid; //bad
            }
            components[i] = comp;


            components[i].FlowDirection = nodeProto + Angle.FromDegrees(90d * chiralityMod);
        }

        for (var j = 0; j < nodeAmount; j++)
        {
            if (j == 0)
            {
                components[j].PriorNodes.Add(GetNetEntity(nodes[nodeAmount - 1]));
            }
            else
            {
                components[j].PriorNodes.Add(GetNetEntity(nodes[j - 1]));
            }

            if (j == nodeAmount - 1)
            {
                var netNextNode = GetNetEntity(nodes[0]);
                components[j].NextNodes.Add(netNextNode);
                var mod = radius * (2f / (float)nodeAmount);
                components[j].SegmentControlPointMultiplier.Add(netNextNode, mod);
            }
            else
            {
                var netNextNode = GetNetEntity(nodes[j + 1]);
                components[j].NextNodes.Add(netNextNode);
                var mod = radius * (2f / (float)nodeAmount);
                components[j].SegmentControlPointMultiplier.Add(netNextNode, mod);
            }
            components[j].LockFlowDirection = true;
            Dirty(nodes[j], components[j]);
        }
        return well;
    }

    /// <summary>
    /// Figures out where the arrival and departure points along the well's flow should be, and stores those in the well's component.
    /// </summary>
    /// <param name="wells">A list of wells to organise.</param>
    public void OrganiseWells(List<EntityUid> wells)
    {
        var maxAngle = _riverConfigs.WellMaxExitAngle;
        foreach (var well in wells)
        {
            if (!TryComp<RiverWellComponent>(well, out var wellComp))
            {
                continue;
            }
            var wellPos = _transform.GetWorldPosition(well);

            // Sort connections in order, from left to right/counter-clockwise to clockwise.
            List<EntityUid> sortedConnectedWells = new();
            foreach (var connection in wellComp.ConnectedWells)
            {
                var connectionDirection = Angle.FromWorldVec(_transform.GetWorldPosition(connection) - wellPos);
                if (sortedConnectedWells.Count == 0)
                {
                    sortedConnectedWells.Add(connection);
                }
                else
                {
                    var counter = 0;
                    var insert = false;
                    foreach (var otherConnection in sortedConnectedWells)
                    {
                        var otherConnectionDir = Angle.FromWorldVec(_transform.GetWorldPosition(otherConnection) - wellPos);
                        var shortestDistance = Angle.ShortestDistance(connectionDirection, otherConnectionDir);
                        if (Math.Max(connectionDirection, otherConnectionDir) == connectionDirection) //Is otherConnection further right than Connection?
                        {
                            insert = true;
                            break;
                        }
                        counter++;
                    }
                    if (insert)
                    {
                        sortedConnectedWells.Insert(counter, connection);
                    }
                    else
                    {
                        sortedConnectedWells.Add(connection);
                    }
                }
            }

            for (var i = 0; i < sortedConnectedWells.Count; i++)
            {
                var focusConnection = sortedConnectedWells[i];
                var focusPos = _transform.GetWorldPosition(focusConnection);
                var focusTangent = Angle.FromWorldVec(focusPos - wellPos);
                Angle leftRiverAngle = new();
                Angle rightRiverAngle = new();
                if (sortedConnectedWells.Count == 1)
                {
                    leftRiverAngle = Angle.FromDegrees(focusTangent.Degrees + maxAngle);
                    rightRiverAngle = Angle.FromDegrees(focusTangent.Degrees - maxAngle);
                }
                else
                {
                    //Check against neighbouring tangents, assign good arrival and departure thingies.

                    //Left
                    var iLeft = i - 1;
                    if (iLeft < 0)
                    {
                        iLeft = sortedConnectedWells.Count - 1;
                    }
                    var leftConnection = sortedConnectedWells[iLeft];
                    var leftPos = _transform.GetWorldPosition(leftConnection);
                    var leftTangent = Angle.FromWorldVec(leftPos - wellPos);
                    leftRiverAngle = Angle.ShortestDistance(focusTangent, leftTangent) * 0.5d + focusTangent;

                    if (leftRiverAngle > Angle.FromDegrees(focusTangent.Degrees + maxAngle) || leftRiverAngle < focusTangent)
                    {
                        leftRiverAngle = Angle.FromDegrees(focusTangent.Degrees + maxAngle);
                    }

                    //Right
                    var iRight = i + 1;
                    if (iRight >= sortedConnectedWells.Count)
                    {
                        iRight = 0;
                    }

                    var rightConnection = sortedConnectedWells[iRight];
                    var rightPos = _transform.GetWorldPosition(rightConnection);
                    var rightTangent = Angle.FromWorldVec(rightPos - wellPos);
                    rightRiverAngle = Angle.ShortestDistance(focusTangent, rightTangent) * 0.5d + focusTangent;

                    if (rightRiverAngle < Angle.FromDegrees(focusTangent.Degrees - maxAngle) || rightRiverAngle > focusTangent)
                    {
                        rightRiverAngle = Angle.FromDegrees(focusTangent.Degrees - maxAngle);
                    }
                }

                // Get the nodes at the left and right RiverAngle.
                var closestLeftAngle = new Angle();
                var closestRightAngle = new Angle();
                var leftNode = EntityUid.Invalid;
                var rightNode = EntityUid.Invalid;
                foreach (var node in wellComp.WellNodes)
                {
                    var nodeAngle = Angle.FromWorldVec(_transform.GetWorldPosition(node) - wellPos);

                    var leftDistance = Math.Abs(Angle.ShortestDistance(leftRiverAngle, nodeAngle));
                    if (leftDistance < closestLeftAngle || leftNode == EntityUid.Invalid)
                    {
                        leftNode = node;
                        closestLeftAngle = leftDistance;
                    }

                    var rightDistance = Math.Abs(Angle.ShortestDistance(rightRiverAngle, nodeAngle));
                    if (rightDistance < closestRightAngle || rightNode == EntityUid.Invalid)
                    {
                        rightNode = node;
                        closestRightAngle = rightDistance;
                    }
                }

                if (wellComp.FlowRotation == Chirality.Clockwise)
                {
                    wellComp.Connections.Add(focusConnection, new ArrivalDeparturePair(rightNode, leftNode));
                }
                else
                {
                    wellComp.Connections.Add(focusConnection, new ArrivalDeparturePair(leftNode, rightNode));
                }
            }
        }
    }

    /// <summary>
    /// A probably quite expensive method which checks if a line intersects with any river segment and returns the two nodes of said intersection.
    /// </summary>
    /// <param name="point1">The first point of the line. The distance to this point is considered when picking the closest intersecting segment</param>
    /// <param name="point2">The second point of the line</param>
    /// <param name="startNode">Returns the starting node of the nearest intersecting river segment. The river flows from here</param>
    /// <param name="endNode">Returns the end node of the nearest intersecting river segment. The river flows to here</param>
    /// <param name="distance">The distance in metres to the nearest point on the bezier from point1. Is *not* the closest distance along the line.</param>
    /// <returns>True if the line intersects with any river segment</returns>
    public bool CheckAnyRiverIntersection(Vector2 point1, Vector2 point2, out EntityUid startNode, out EntityUid endNode, out float distance)
    {
        startNode = EntityUid.Invalid;
        endNode = EntityUid.Invalid;

        var closestDistance = -1f;
        var nodeEnumerator = EntityManager.AllEntityQueryEnumerator<RiverNodeComponent>();
        while (nodeEnumerator.MoveNext(out var node, out var nodeRiverComp))
        {
            if (nodeRiverComp == null)
            {
                continue;
            }
            var nextNodes = GetEntityList(nodeRiverComp.NextNodes);
            foreach (var nextNode in nextNodes)
            {
                if (CheckRiverSegmentIntersect(point1, point2, node, nextNode))
                {
                    var startPos = _transform.GetWorldPosition(node);
                    var endPos = _transform.GetWorldPosition(nextNode);

                    if (!TryComp<RiverNodeComponent>(nextNode, out var nextComp))
                    {
                        continue;
                    }

                    var netNextNode = GetNetEntity(nextNode);
                    if (!nodeRiverComp.SegmentControlPointMultiplier.ContainsKey(netNextNode))
                    {
                        continue;
                    }
                    var controlPointModifier = nodeRiverComp.SegmentControlPointMultiplier[netNextNode];
                    var controlPoint1 = startPos + nodeRiverComp.FlowDirection.ToWorldVec() * controlPointModifier;
                    var controlPoint2 = endPos + -nextComp.FlowDirection.ToWorldVec() * controlPointModifier;
                    var tempDistance = CubicDistanceToBezier(point1, startPos, controlPoint1, controlPoint2, endPos, out _, out _, SegmentResolution);
                    if (closestDistance == -1f || tempDistance < closestDistance)
                    {
                        closestDistance = tempDistance;
                        startNode = node;
                        endNode = nextNode;
                    }
                }
            }
        }
        nodeEnumerator.Dispose();
        distance = closestDistance;
        return closestDistance > 0;
    }

    /// <summary>
    /// Checks if a node can cleanly connect with another node.
    /// </summary>
    /// <param name="originPos">The position of the node that is to flow into the destinationPos</param>
    /// <param name="destinationPos">The position of the node that is flow away from the originPos</param>
    /// <param name="originFlowDirection">The direction of flow of the originPos</param>
    /// <param name="destinationFlowDirection">The direction of flow of the destinationPos</param>
    /// <returns></returns>
    public static bool CheckCleanConnect(Vector2 originPos, Vector2 destinationPos, Angle originFlowDirection, Angle destinationFlowDirection)
    {
        var originToDestination = Angle.FromWorldVec(destinationPos - originPos);

        var originDirDiff = Angle.ShortestDistance(originToDestination, originFlowDirection);
        var destDirDiff = Angle.ShortestDistance(originToDestination, destinationFlowDirection);
        var destDirDiffMirrored = -destDirDiff;

        if (Math.Abs(originDirDiff) < Angle.FromDegrees(90d) &&
            Math.Abs(destDirDiff) < Angle.FromDegrees(90d) &&
            Math.Abs(Angle.ShortestDistance(originDirDiff, destDirDiffMirrored)) < Angle.FromDegrees(45d))
        {
            return true;
        }
        return false;
    }
}

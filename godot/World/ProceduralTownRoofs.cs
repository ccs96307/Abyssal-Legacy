using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

/// <summary>Projects pitched roof planes from the outline of the occupied building footprint.</summary>
internal static class ProceduralTownRoofs
{
    private const int Tile = ProceduralTownExperiment.TilePixels;
    // Keep the generated domestic silhouettes slightly lower against the
    // adventurer. Low wings calculate their pitch from the shared join rise;
    // leave those (and civic roofs) untouched so attached roof planes stay put.
    internal const float StandardRoofRiseScale = .82f;
    private readonly record struct SouthGableRun(int StartCellX, int EndCellX, int CellY);
    private readonly record struct RoofWing(int X, int Y, int Width, int Depth, bool Hipped,
        bool FrontCrossGable, int SupportX, int SupportY, int SupportWidth, int SupportDepth);

    internal static void Paint(Image canvas, TownStructure structure, Vector2I origin, int wallHeight,
        TownBuildingMaterials materials, bool massingOnly = false, TownRoofBreach? roof = null, float snow = 0)
    {
        int left = structure.Cells.Min(cell => cell.X) * Tile;
        int top = structure.Cells.Min(cell => cell.Y) * Tile;
        int width = (structure.Cells.Max(cell => cell.X) + 1) * Tile - left;
        int depth = (structure.Cells.Max(cell => cell.Y) + 1) * Tile - top;
        int wallRise = TownProjection.ScreenHeight(wallHeight);
        // Partition joined plans into their broadest rectangular wings. Each wing
        // gets a single, stable ridge; this keeps an L or T plan from becoming a
        // concentric, pyramidal roof with texture direction changing at every pixel.
        int stride = width + 2;
        int[] distances = new int[stride * (depth + 2)];
        int[] wingAtPixel = new int[width * depth];
        bool[] roofValley = new bool[width * depth];
        bool[] axisEastWestAtPixel = new bool[width * depth];
        int cellsWide = width / Tile, cellsDeep = depth / Tile;
        // Pitch is a constant rise/run ratio, so broad roofs keep a real ridge
        // instead of flattening into oversized centre plateaus.
        int lowWingRun = structure.HigherWall.X != 0 ? width : depth;
        float pitch = structure.LowWing
            ? structure.LowWingRise > 0
                ? Mathf.Clamp(structure.LowWingRise / (float)Math.Max(1, lowWingRun), .05f, .80f)
                : .58f
            : structure.Civic ? .72f : structure.RoofMaterial switch
            {
                "slate" => .64f,
                "terracotta" => .72f,
                _ => .60f,
            };
        if (!structure.Civic && !structure.LowWing && !structure.HasLowWing)
            pitch *= StandardRoofRiseScale;
        int Lift(int level) => Mathf.RoundToInt(Math.Max(level - 1, 0) * pitch);
        bool[] occupiedCells = new bool[cellsWide * cellsDeep];
        var wings = new List<RoofWing>();
        foreach (var cell in structure.Cells)
        {
            occupiedCells[(cell.Y - top / Tile) * cellsWide + cell.X - left / Tile] = true;
        }
        bool[] assigned = new bool[occupiedCells.Length];
        Vector2I lowWingJoin = structure.HigherWall;
        for (int y0 = 0; y0 < cellsDeep; y0++)
        for (int x0 = 0; x0 < cellsWide; x0++)
        {
            int start = y0 * cellsWide + x0;
            if (!occupiedCells[start] || assigned[start]) continue;
            int bestW = 1, bestH = 1, bestArea = 1;
            int commonWidth = cellsWide - x0;
            for (int h = 1; y0 + h <= cellsDeep; h++)
            {
                int rowWidth = 0;
                while (rowWidth < commonWidth && occupiedCells[(y0 + h - 1) * cellsWide + x0 + rowWidth]
                    && !assigned[(y0 + h - 1) * cellsWide + x0 + rowWidth]) rowWidth++;
                commonWidth = Math.Min(commonWidth, rowWidth);
                if (commonWidth == 0) break;
                int area = commonWidth * h;
                if (area > bestArea) (bestW, bestH, bestArea) = (commonWidth, h, area);
            }
            bool shapeHasExposedWings = structure.Building.Shape is Layout.FootprintShape.L or Layout.FootprintShape.U;
            bool frontCrossGable = !structure.LowWing && !structure.HasLowWing
                && (shapeHasExposedWings || structure.Style % 6 == 0) && bestW >= 2 && bestH >= 2
                && y0 + bestH == cellsDeep;
            AddWing(x0, y0, bestW, bestH, frontCrossGable);
            for (int yy = y0; yy < y0 + bestH; yy++)
            for (int xx = x0; xx < x0 + bestW; xx++)
            {
                assigned[yy * cellsWide + xx] = true;
            }

            void AddWing(int wx, int wy, int ww, int wh, bool crossGable)
            {
                int wingWidth = ww * Tile, wingDepth = wh * Tile;
                int wingIndex = wings.Count;
                bool hipped = !crossGable && !structure.HasLowWing && !structure.LowWing
                    && structure.Building.Shape == Layout.FootprintShape.Rectangle
                    && Math.Min(ww, wh) >= 2 && !structure.Civic
                    && ww == wh && (structure.Style + wingIndex) % 3 == 0;
                int sx = wx, sy = wy, sw = ww, sd = wh;
                bool expanded;
                do
                {
                    expanded = false;
                    if (CanExpandLeft(sx, sy, sd)) { sx--; sw++; expanded = true; }
                    if (CanExpandRight(sx, sy, sw, sd)) { sw++; expanded = true; }
                    if (CanExpandUp(sx, sy, sw)) { sy--; sd++; expanded = true; }
                    if (CanExpandDown(sy, sx, sw, sd)) { sd++; expanded = true; }
                } while (expanded);
                    // A transverse connector extended over a deep side wing must
                    // pitch along its span, or a clipped rear hip splits the front pediment.
                    if (crossGable && sw > ww && ww >= wh) crossGable = false;
                wings.Add(new RoofWing(wx, wy, ww, wh, hipped, crossGable, sx, sy, sw, sd));

                bool CanExpandLeft(int x, int y, int h)
                {
                    if (x <= 0) return false;
                    for (int row = y; row < y + h; row++)
                        if (!occupiedCells[row * cellsWide + x - 1]) return false;
                    return true;
                }
                bool CanExpandRight(int x, int y, int w, int h)
                {
                    if (x + w >= cellsWide) return false;
                    for (int row = y; row < y + h; row++)
                        if (!occupiedCells[row * cellsWide + x + w]) return false;
                    return true;
                }
                bool CanExpandUp(int x, int y, int w)
                {
                    if (y <= 0) return false;
                    for (int col = x; col < x + w; col++)
                        if (!occupiedCells[(y - 1) * cellsWide + col]) return false;
                    return true;
                }
                bool CanExpandDown(int y, int x, int w, int h)
                {
                    if (y + h >= cellsDeep) return false;
                    for (int col = x; col < x + w; col++)
                        if (!occupiedCells[(y + h) * cellsWide + col]) return false;
                    return true;
                }
            }
        }

        // Adjacent gables grow rectangular support planes into their connected
        // spine. The court remains empty because support growth is clipped to the
        // true occupied plan. Where two supports overlap, the higher plane owns
        // the roof pixel; equal heights form a continuous water valley seam.
        for (int wingIndex = 0; wingIndex < wings.Count; wingIndex++)
        {
            RoofWing wing = wings[wingIndex];
            int supportWidth = wing.SupportWidth * Tile, supportDepth = wing.SupportDepth * Tile;
            bool ridgeEastWest = wing.Width >= wing.Depth && !wing.FrontCrossGable;
            for (int py = wing.SupportY * Tile + 1; py < wing.SupportY * Tile + 1 + supportDepth; py++)
            for (int px = wing.SupportX * Tile + 1; px < wing.SupportX * Tile + 1 + supportWidth; px++)
            {
                if (!occupiedCells[(py - 1) / Tile * cellsWide + (px - 1) / Tile]) continue;
                int localX = px - (wing.SupportX * Tile + 1);
                int localY = py - (wing.SupportY * Tile + 1);
                int across = structure.LowWing
                    ? lowWingJoin.X < 0 ? supportWidth - localX
                        : lowWingJoin.X > 0 ? localX + 1
                        : lowWingJoin.Y < 0 ? supportDepth - localY
                        : localY + 1
                    : ridgeEastWest ? Math.Min(localY, supportDepth - 1 - localY)
                        : Math.Min(localX, supportWidth - 1 - localX);
                if (wing.Hipped)
                {
                    int end = ridgeEastWest ? Math.Min(localX + 1, supportWidth - localX)
                        : Math.Min(localY + 1, supportDepth - localY);
                    across = Math.Min(across, end * 3 / 2);
                }
                int level = across + 1;
                int pixelIndex = (py - 1) * width + px - 1;
                int mapIndex = py * stride + px;
                int oldLevel = distances[mapIndex];
                if (level > oldLevel)
                {
                    distances[mapIndex] = level;
                    wingAtPixel[pixelIndex] = wingIndex;
                    axisEastWestAtPixel[pixelIndex] = ridgeEastWest;
                    roofValley[pixelIndex] = false;
                }
                else if (level == oldLevel)
                {
                    RoofWing owner = wings[wingAtPixel[pixelIndex]];
                    // Equal, parallel pitches are a coincident plane, not a
                    // valley. Reserve the dark seam for intersecting pitch axes.
                    if (axisEastWestAtPixel[pixelIndex] != ridgeEastWest)
                        roofValley[pixelIndex] = true;
                    if (wing.Width * wing.Depth > owner.Width * owner.Depth)
                    {
                        distances[mapIndex] = level;
                        wingAtPixel[pixelIndex] = wingIndex;
                        axisEastWestAtPixel[pixelIndex] = ridgeEastWest;
                    }
                }
            }
        }

        // Where a rear gable would eclipse the next frontage, fold it
        // into a clipped hip. Follow each occupied run of L and U wings.
        var rearHip = new bool[distances.Length];
        if (structure.BackClearance < 11)
        {
            float rise = (structure.BackClearance * 22 - wallRise - 9) / TownProjection.HeightScale;
            for (int x = 1; x <= width; x++)
            {
                int run = 0;
                for (int y = 1; y <= depth; y++)
                {
                    int i = y * stride + x;
                    if (distances[i] == 0) { run = 0; continue; }
                    int limit = 1 + Math.Max(0,(int)((rise + .76f * run++) / pitch));
                    if (limit < distances[i]) { distances[i] = limit; rearHip[i] = true; }
                }
            }
        }
        Image? gable = materials.Wall(structure);
        // Close each exposed north/south gable edge directly from the completed
        // roof silhouette. Occupancy clipping keeps courts and recesses open.
        if (!structure.LowWing)
            PaintExposedGables(canvas, gable, occupiedCells, distances, stride,
                width, depth, cellsWide, left, top, origin, wallRise, Lift, massingOnly);
        else
            PaintLowWingEdgeWalls(canvas, gable, distances, stride, wingAtPixel, wings,
                width, depth, left, top, origin, wallRise, Lift, structure.Style, massingOnly);

        var tiles = new TownRoofTiles(structure.RoofMaterial, structure.Glaze);
        Color ridgeCap = tiles.Cap;
        int planeBase = roof?.ReservePlanes(wings.Count * 4) ?? 0;
        Vector3 sun = new Vector3(-.52f, -.38f, .76f).Normalized();
        for (int y = 1; y <= depth; y++)
        for (int x = 1; x <= width; x++)
        {
            int i = y * stride + x;
            int level = distances[i];
            if (level == 0) continue;
            RoofWing wing = wings[wingAtPixel[(y - 1) * width + x - 1]];
            bool ridgeEastWest = wing.Width >= wing.Depth && !wing.FrontCrossGable;
            int localX = x - 1 - wing.SupportX * Tile, localY = y - 1 - wing.SupportY * Tile;
            int supportWidth = wing.SupportWidth * Tile, supportDepth = wing.SupportDepth * Tile;
            // Shade by the analytic plane owning this pixel. Sampling integer
            // Lift values on either side of an eave/ridge made the normal
            // oscillate between roof courses and flattened both pitches.
            float gradientX = 0f, gradientY = 0f;
            if (structure.LowWing)
            {
                if (lowWingJoin.X != 0)
                    gradientX = (lowWingJoin.X < 0 ? -1f : 1f) * pitch;
                else
                    gradientY = (lowWingJoin.Y < 0 ? -1f : 1f) * pitch;
            }
            else
            {
                int planeSideDistance = ridgeEastWest ? Math.Min(localY, supportDepth - 1 - localY)
                    : Math.Min(localX, supportWidth - 1 - localX);
                int planeEndDistance = ridgeEastWest ? Math.Min(localX + 1, supportWidth - localX)
                    : Math.Min(localY + 1, supportDepth - localY);
                int sideSign = ridgeEastWest
                    ? (localY + .5f < supportDepth * .5f ? 1 : -1)
                    : (localX + .5f < supportWidth * .5f ? 1 : -1);
                int endSign = ridgeEastWest
                    ? (localX + .5f < supportWidth * .5f ? 1 : -1)
                    : (localY + .5f < supportDepth * .5f ? 1 : -1);
                if (wing.Hipped && planeEndDistance * 3 / 2 < planeSideDistance)
                {
                    if (ridgeEastWest) gradientX = endSign * pitch * 1.5f;
                    else gradientY = endSign * pitch * 1.5f;
                }
                else if (ridgeEastWest) gradientY = sideSign * pitch;
                else gradientX = sideSign * pitch;
            }
            if (rearHip[i]) { gradientX = 0; gradientY = .76f; }
            float gradientLength = Mathf.Sqrt(gradientX * gradientX + gradientY * gradientY);
            float ridgeX = -gradientY / gradientLength, ridgeY = gradientX / gradientLength;
            float baseRidgeX = ridgeEastWest ? 1f : 0f, baseRidgeY = ridgeEastWest ? 0f : 1f;
            if (ridgeX * baseRidgeX + ridgeY * baseRidgeY < 0f)
            {
                ridgeX = -ridgeX;
                ridgeY = -ridgeY;
            }
            // V increases from ridge to drip edge on the actual pitched surface.
            float slopeX = -gradientX / gradientLength, slopeY = -gradientY / gradientLength;
            float textureSlopeLength = Mathf.Sqrt(1f + gradientLength * gradientLength);
            Vector2 groundPoint = TownProjection.Ground(new Vector2(left + x - 1, top + y - 1));
            int sx = Mathf.RoundToInt(groundPoint.X) - origin.X;
            int sy = Mathf.RoundToInt(groundPoint.Y) - origin.Y - wallRise - TownProjection.ScreenHeight(Lift(level));
            int previous = distances[i - stride];
            int previousGroundY = Mathf.RoundToInt(TownProjection.Ground(new Vector2(left + x - 1, top + y - 2)).Y)
                - origin.Y - wallRise;
            int first = previous == 0 ? sy : Math.Min(sy,
                previousGroundY - TownProjection.ScreenHeight(Lift(previous)));
            // Map tiles in the roof's local tangent basis: U runs along the
            // ridge or hip; V follows the slope at its true surface length.
            int u = Mathf.RoundToInt(localX * ridgeX + localY * ridgeY) + structure.Style * 13;
            int v = Mathf.RoundToInt((localX * slopeX + localY * slopeY) * textureSlopeLength);
            Vector3 normal = new Vector3(-gradientX, -gradientY, 1f).Normalized();
            float incidence = Mathf.Max(0f, normal.Dot(sun));
                float light = .63f + .69f * incidence;
                // Broad enamel highlight toward the ridge, deep lower courses.
                float crest = Math.Clamp(level * 2f / (ridgeEastWest ? supportDepth : supportWidth), 0, 1);
                light *= .77f + .38f * crest;
            var source = tiles.At(u,v, gradientY > .35f);
            if (structure.LowWing)
            {
                int span = lowWingJoin.X != 0 ? supportWidth : supportDepth;
                int distanceToWall = span - level + 1;
                light *= .86f + .14f * Math.Clamp(distanceToWall / 17f, 0f, 1f);
            }
            Color color;
            if (massingOnly)
                color = incidence >= .62f ? TownMassingPalette.RoofLight : TownMassingPalette.RoofShade;
            else
                color = Light(source, light);
            // The unbroken dark verge and shadows below the ridge make the planes
            // read at the same zoom as the adventurer.
            if (!massingOnly && level == 1) color = Light(color, .92f);
            else if (!massingOnly && level == 2) color = Light(color, .97f);
            int sideDistance = ridgeEastWest ? Math.Min(localY, supportDepth - 1 - localY)
                : Math.Min(localX, supportWidth - 1 - localX);
            int endDistance = ridgeEastWest ? Math.Min(localX, supportWidth - 1 - localX)
                : Math.Min(localY, supportDepth - 1 - localY);
            int centerDistance = ridgeEastWest ? Math.Abs(2 * localY + 1 - supportDepth)
                : Math.Abs(2 * localX + 1 - supportWidth);
            int hipDistance = wing.Hipped ? Math.Abs(2 * sideDistance - 3 * endDistance) : int.MaxValue;
            int seam = structure.LowWing ? int.MaxValue
                : level == sideDistance + 1 ? Math.Min(centerDistance, hipDistance) : hipDistance;
            if (rearHip[i] != rearHip[i + stride] && distances[i+stride] != 0) seam = 2;
            if (seam <= 7)
            {
                if (massingOnly) color = TownMassingPalette.Ridge;
                else
                {
                    // Overlapping cap tiles turn the two roof planes into one
                    // legible ridge. Keep joint marks at cap intervals only.
                    int along = ridgeEastWest ? localX : localY;
                        float crown = seam <= 2 ? 1.26f : seam <= 4 ? 1.04f : .62f;
                    if (Mathf.PosMod(along, 16) == 0) crown *= .9f;
                    color = Light(ridgeCap, crown);
                }
            }
            // Where the greedy plan decomposition joins two roof wings, draw a
            // narrow, continuous valley seam. This makes the structural
            // intersection legible at normal zoom instead of reading as a
            // texture change across one enormous plane.
            int wingIndex = wingAtPixel[(y - 1) * width + x - 1];
            bool valley = roofValley[(y - 1) * width + x - 1];
            bool joinsWing = x < width && distances[i + 1] > 0
                && wingAtPixel[(y - 1) * width + x] != wingIndex
                && axisEastWestAtPixel[(y - 1) * width + x] != axisEastWestAtPixel[(y - 1) * width + x - 1]
                || y < depth && distances[i + stride] > 0
                && wingAtPixel[y * width + x - 1] != wingIndex
                && axisEastWestAtPixel[y * width + x - 1] != axisEastWestAtPixel[(y - 1) * width + x - 1];
            if (valley) color = massingOnly ? TownMassingPalette.Shadow : Light(color, .72f);
            else if (joinsWing) color = massingOnly ? TownMassingPalette.Shadow : Light(color, .78f);
            else if (massingOnly && (x > 1 && wingAtPixel[(y - 1) * width + x - 2] != wingIndex
                || y > 1 && wingAtPixel[(y - 2) * width + x - 1] != wingIndex))
                color = TownMassingPalette.Shadow;
            uint underSnow = 0;
                // Draw the verge in the sampled plane itself. Stamping the west
                // edge early lets the following tile columns overwrite its trim.
                if (!massingOnly)
                {
                    int offset = (x - 1) % Tile;
                    int rim = offset < 4 && distances[i - offset - 1] == 0 ? offset
                        : Tile - 1 - offset < 4 && distances[i + Tile - offset] == 0 ? Tile - 1 - offset : -1;
                    if (rim >= 0) color = TownRoofTiles.Fascia[rim];
                    else if (snow > 0)
                    {
                        // Sample in plan coordinates across hips and valleys.
                        // A continuous melt line avoids a cut at each change
                        // of normal. Use the normal for lighting, not depth.
                        float phase = left * .091f + top * .054f;
                        float drift = MathF.Sin(x * .035f + y * .019f + phase)
                            + .49f * MathF.Cos(y * .071f - x * .047f + phase)
                            + .20f * MathF.Sin(x * .18f + y * .104f);
                        float span = (ridgeEastWest ? supportDepth : supportWidth) * .5f;
                        float deposit = snow * (.73f + .14f * MathF.Sin(phase));
                        float melt = span * (1f - deposit + drift * (.34f - .24f*snow));
                        float lip = level - MathF.Max(4, melt);
                        float weight = Math.Min(1f,snow*3f);
                        if (lip >= 0)
                        {
                            if (roof != null && weight > .65f) underSnow = color.ToRgba32();
                            float tone = .18f + (incidence - .42f) * .95f + crest * .39f
                                + .044f * drift;
                            // Broad blue reflection at the foot, a narrow soft
                            // crown and a sharp folded edge at the ridge.
                            var frost = new Color(.43f,.58f,.77f).Lerp(new Color(1f,.985f,.92f),
                                Math.Clamp(tone, .07f, .98f));
                            if (valley || joinsWing) frost = frost.Darkened(.16f);
                            else if (seam <= 3) frost = new Color(.96f,.99f,1f);
                            else if (seam < 10) frost = frost.Lightened(.25f);
                            if (lip < 1.8f) frost = new Color(.48f,.63f,.75f);
                            else if (lip < 4) frost = frost.Lightened(.48f);
                            float cover = .59f+.09f*snow+.09f*Math.Clamp(lip/22f,0f,1f);
                            // Wind scours the steep sides of raised ridge tiles.
                            // Retain a thin line of frost along their crown.
                            if (seam is >= 3 and <= 7)
                                cover *= Math.Clamp(.47f+.15f*drift,.28f,.73f);
                            color = color.Lerp(frost, weight * cover);
                        }
                        else if (lip >= -3) color = color.Darkened(weight*.29f);
                    }
                }
            for (int screenY = first; screenY <= sy; screenY++)
            {
                Put(canvas, sx, screenY, color);
                if (roof != null)
                {
                    int face = slopeY > 0 ? 1 : slopeX > 0 ? 2 : slopeX < 0 ? 3 : 4;
                    int plane = seam <= 7 || valley || joinsWing || gradientY > .35f
                        ? 0 : planeBase + wingIndex * 4 + face;
                    roof.Record(sx,screenY,plane,u,v,color,underSnow);
                }
            }

            bool southEave = distances[i + stride] == 0;
            bool westEave = distances[i - 1] == 0;
            bool eastEave = distances[i + 1] == 0;
            if (southEave)
            {
                for (int trim = 0; trim < TownProjection.ScreenHeight(7); trim++)
                {
                    Color edge = massingOnly ? TownMassingPalette.Shadow : TownRoofTiles.Fascia[trim];
                    // A small boxed fascia projects beyond the wall plane and
                    // gives the eave a readable thickness after depth compression.
                    for (int overhang = westEave ? 0 : -1; overhang <= (eastEave ? 0 : 1); overhang++)
                        Put(canvas, sx + overhang, sy + trim, edge);
                }
            }
            else if (westEave || eastEave)
            {
                Color fascia = massingOnly ? TownMassingPalette.Shadow
                    : new Color("#80684d");
                int outward = westEave ? -1 : 1;
                for (int trim = 0; trim < 4; trim++)
                for (int overhang = 0; overhang < 4; overhang++)
                    Put(canvas, sx - outward * overhang, sy + trim,
                                massingOnly ? fascia : TownRoofTiles.Fascia[overhang]);
            }

        }

        if (!massingOnly && !structure.LowWing)
            PaintSouthGableWindows(canvas, structure, materials, occupiedCells, distances, stride,
                cellsWide, left, top, origin, wallRise, Lift, snow);

        if (!massingOnly)
            StampFeatures(canvas, structure, materials, distances, stride, wings,
                left, top, origin, wallRise, Lift, snow);
    }

    private static void PaintExposedGables(Image canvas, Image? wall, bool[] occupied,
        int[] roofLevels, int stride, int width, int depth, int cellsWide,
        int left, int top, Vector2I origin, int wallRise, Func<int, int> lift, bool massingOnly)
    {
        // Build the wall directly under the roof's actual exposed silhouette.
        // Wing decomposition is only an implementation detail: using each
        // rectangle's nominal width here split expanded support into several
        // undersized triangles and left gaps along compound frontages.
        for (int py = 1; py <= depth; py++)
        for (int px = 1; px <= width; px++)
        {
            int level = roofLevels[py * stride + px];
            if (level <= 1) continue;
            // Only the actual boundary pixel needs a wall. Occupancy changes at
            // cell granularity, but projecting all 32 rows as gable pixels made
            // repeated rectangles and wasted time on broad frontages.
            bool exposedNorth = roofLevels[(py - 1) * stride + px] == 0;
            bool exposedSouth = roofLevels[(py + 1) * stride + px] == 0;
            if (!exposedNorth && !exposedSouth) continue;

            Vector2 ground = TownProjection.Ground(new Vector2(left + px - 1, top + py - 1));
            int x = Mathf.RoundToInt(ground.X) - origin.X;
            int wallTop = Mathf.RoundToInt(ground.Y) - origin.Y - wallRise;
            int roofTop = wallTop - TownProjection.ScreenHeight(lift(level));
            for (int y = roofTop; y <= wallTop; y++)
            {
                Color color = massingOnly ? TownMassingPalette.Wall
                    : Sample(wall, px - 1, wallRise + y - wallTop, new Color("#c0a77d"));
                if (!massingOnly && y - roofTop < 10)
                    color = color.Lerp(new Color("#5a3f41"), (10 - y + roofTop) * .034f);
                if (color.A <= 0) color = new Color("#c0a77d");
                Put(canvas, x, y, massingOnly ? color : Light(color, .94f));
            }
        }
    }

    private static void PaintSouthGableWindows(Image canvas, TownStructure structure,
        TownBuildingMaterials materials, bool[] occupied, int[] roofLevels, int stride,
        int cellsWide, int left, int top, Vector2I origin, int wallRise, Func<int, int> lift, float snow)
    {
        int cellsDeep = occupied.Length / cellsWide;
        using Image? vent = materials.Get("clean_vent") is { } ventSource
            ? (Image)ventSource.Duplicate() : null;
        Image? attic = materials.Get("civic_lancet");
        vent?.Resize(14, TownProjection.ScreenHeight(14), Image.Interpolation.Nearest);

        bool hasLoft = false;
        foreach (SouthGableRun run in FindSouthGableRuns(occupied, cellsWide, cellsDeep).OrderByDescending(g => g.CellY))
        {
            int startX = run.StartCellX * Tile;
            int endX = (run.EndCellX + 1) * Tile - 1;
            int edgeY = (run.CellY + 1) * Tile - 1;
            int mapY = edgeY + 1;
            int peakLevel = 0, peakX = (startX + endX) / 2;
            for (int px = startX + 1; px <= endX + 1; px++)
            {
                int level = roofLevels[mapY * stride + px];
                if (level > peakLevel)
                {
                    peakLevel = level;
                    peakX = px - 1;
                }
            }
            int peakRise = TownProjection.ScreenHeight(lift(peakLevel));
            if (peakRise <= 0) continue;
            // L-shaped wings can step down abruptly immediately beside the
            // highest point. Fit the whole window under the actual eave profile.
            int paneHeight = 0;
            for (int h = Math.Min(38, peakRise - 18); h >= 20 && paneHeight == 0; h -= 2)
            {
                int half = h / 2 + 1;
                int best = -1;
                for (int candidate = Math.Max(startX + half, peakX - half);
                     candidate <= Math.Min(endX - half, peakX + half); candidate++)
                {
                    bool fits = true;
                    for (int p = candidate - half; p <= candidate + half; p++)
                        if (TownProjection.ScreenHeight(lift(roofLevels[mapY * stride + p + 1])) < h + 11)
                        { fits = false; break; }
                    if (fits && (best < 0 || Math.Abs(candidate - peakX) < Math.Abs(best - peakX)))
                        best = candidate;
                }
                if (best < 0) continue;
                peakX = best;
                paneHeight = h;
            }
            Vector2 ground = TownProjection.Ground(new Vector2(left + peakX, top + edgeY));
            int centerX = Mathf.RoundToInt(ground.X) - origin.X;
            int wallTop = Mathf.RoundToInt(ground.Y) - origin.Y - wallRise;
            int roofTop = wallTop - peakRise;
            int runWidth = endX - startX + 1;

            if (!hasLoft && paneHeight == 0 && !structure.Building.IsPlazaFront &&
                TownLoftFront.Draw(canvas, structure, centerX, wallTop,
                    Math.Min(endX-peakX, peakX-startX),
                    dx => TownProjection.ScreenHeight(lift(roofLevels[mapY*stride+peakX+dx+1])), snow))
            {
                hasLoft = true;
                continue;
            }

            // Give each frontage a legible roof structure. The old repeated
            // short diagonals read as identical studs; these few long members
            // follow the actual gable silhouette and leave the attic bay open.
            Color timberLight = new("#d4a466"), frameTone = new("#996038");
            void Member(int x0, int y0, int x1, int y1, int thickness = 2)
            {
                int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
                int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
                int error = dx + dy;
                while (true)
                {
                    int column = peakX + x0 - centerX;
                    if (column >= startX && column <= endX)
                    {
                        int limit = wallTop - TownProjection.ScreenHeight(lift(roofLevels[mapY * stride + column + 1])) + 3;
                        for (int t = 0; t < thickness; t++)
                            if (y0+t >= limit && y0+t < wallTop)
                                Put(canvas, x0, y0+t, t == 0 ? timberLight : frameTone);
                    }
                    if (x0 == x1 && y0 == y1) break;
                    int twice = 2 * error;
                    if (twice >= dy) { error += dy; x0 += sx; }
                    if (twice <= dx) { error += dx; y0 += sy; }
                }
            }
            if (structure.Civic)
            {
                // Civic stone gables use a restrained raking course and one
                // lintel-like band instead of exposed timber framing.
                timberLight = new Color("#cbb58d");
                frameTone = new Color("#8e806c");
                if (peakRise >= 28)
                {
                    int half = Math.Max(8, runWidth / 2 - 5);
                    Member(centerX - half, wallTop - 3, centerX, roofTop + 3, 2);
                    Member(centerX, roofTop + 3, centerX + half, wallTop - 3, 2);
                    int bandY = wallTop - peakRise / 3;
                    Member(centerX - half / 2, bandY, centerX + half / 2, bandY, 1);
                }
            }
            else if (peakRise >= 22)
            {
                int bay = peakRise >= 38 ? Math.Min(25, peakRise / 3 + 10) : 19;
                int leftEave = centerX + startX - peakX + 3;
                int rightEave = centerX + endX - peakX - 3;
                int peakScreenX = centerX;
                int peakY = roofTop + 4;
                var use = structure.Building.Use;
                if (use is Layout.BuildingUse.Workshop or Layout.BuildingUse.Storehouse)
                {
                    // Work buildings carry a broad tie and paired principal
                    // rafters, with no small decorative infill.
                    int collarY = wallTop - Math.Min(peakRise - 8, Math.Max(12, peakRise * 2 / 3));
                    Member(leftEave, wallTop - 4, peakScreenX, peakY, 3);
                    Member(peakScreenX, peakY, rightEave, wallTop - 4, 3);
                    Member(leftEave + 5, collarY, rightEave - 5, collarY, 3);
                }
                else
                {
                    // Homes, shops and inns get a centered king post and a
                    // clean fan whose feet stop outside the window's clear bay.
                    Member(leftEave, wallTop - 4, peakScreenX, peakY, 2);
                    Member(peakScreenX, peakY, rightEave, wallTop - 4, 2);
                    if (peakRise >= 34)
                    {
                        int fanY = wallTop - peakRise / 2;
                        Member(peakScreenX, peakY + 3, peakScreenX, fanY, 2);
                        Member(peakScreenX - bay - 5, fanY, peakScreenX, peakY + 5, 2);
                        Member(peakScreenX, peakY + 5, peakScreenX + bay + 5, fanY, 2);
                    }
                }
            }
            if (paneHeight > 0 && attic is not null)
            {
                using var casement = (Image)attic.Duplicate();
                int paneWidth = Mathf.RoundToInt(paneHeight * .8f);
                casement.Resize(paneWidth, paneHeight, Image.Interpolation.Bilinear);
                // Frame the attic bay under the actual sloping rafters.
                foreach (int direction in new[] { -1, 1 })
                for (int strip = -2; strip <= 2; strip++)
                {
                    int delta = direction * (paneWidth / 2 + 10) + strip;
                    int post = peakX + delta;
                    if (post < startX || post > endX) continue;
                    int postHeight = TownProjection.ScreenHeight(lift(roofLevels[mapY * stride + post + 1]));
                    Color timber = new(strip == -2 ? "#d4a466" : strip == 2 ? "#694537" : "#996038");
                    for (int y = wallTop - postHeight + 2; y < wallTop; y++)
                        Put(canvas, centerX + delta, y, timber);
                }
                int windowX = centerX - casement.GetWidth() / 2;
                int windowY = wallTop - paneHeight - 5;
                if (!structure.Civic && structure.Style % 3 == 1)
                    PaintRoseWindow(canvas, centerX, wallTop - 5 - paneHeight / 2, paneHeight / 2);
                else
                    canvas.BlendRect(casement, new Rect2I(Vector2I.Zero, casement.GetSize()),
                        new Vector2I(windowX, windowY));
                // A continuous timber tie closes the base of the integrated
                // gable and keeps the centered window seated in the wall.
                for (int dx = startX; dx <= endX; dx++)
                    Put(canvas, Mathf.RoundToInt(TownProjection.Ground(
                        new Vector2(left + dx, top + edgeY)).X) - origin.X,
                        wallTop - 1, new Color("#63452f"));
                continue;
            }

            // Smaller gables keep their attic vent and a simple king post.
            int rose = Math.Min(11,peakRise/3);
            bool smallRose = rose >= 7 && structure.Building.Use is Layout.BuildingUse.Inn
                or Layout.BuildingUse.Shop or Layout.BuildingUse.Shrine
                && peakX-rose>=startX && peakX+rose<=endX &&
                Enumerable.Range(peakX-rose,2*rose+1).All(col =>
                    TownProjection.ScreenHeight(lift(roofLevels[mapY*stride+col+1])) >= 2*rose+5);
            if (vent is not null && !smallRose)
            {
                int ventCenterY = wallTop - Math.Max(8, peakRise * 45 / 100);
                bool paired = runWidth >= 68;
                int spacing = paired ? 10 : 0;
                for (int offset = -spacing; offset <= spacing; offset += 20)
                {
                    int cx = peakX + offset;
                    if (cx - 7 < startX || cx + 7 > endX) continue;
                    if (Enumerable.Range(cx - 1, 3).Any(col =>
                        TownProjection.ScreenHeight(lift(roofLevels[mapY * stride + col + 1]))
                        < wallTop - ventCenterY + vent.GetHeight() / 2)) continue;
                    Stamp(canvas, vent, centerX + offset, ventCenterY + vent.GetHeight() / 2);
                }
            }
            int kingPostX = Mathf.RoundToInt(TownProjection.Ground(
                new Vector2(left + peakX, top + edgeY)).X) - origin.X;
            for (int y = roofTop + 1; y < wallTop; y++) Put(canvas, kingPostX, y, new Color("#63452f"));
            if (smallRose)
            {
                PaintRoseWindow(canvas,centerX,wallTop-rose-3,rose);
                structure.Windows?.Capture(canvas,new Rect2I(centerX-rose,wallTop-2*rose-3,
                    2*rose+1,2*rose+1),"gallery");
            }
            if (runWidth > Tile)
                for (int dx = startX; dx <= endX; dx++)
                    Put(canvas, Mathf.RoundToInt(TownProjection.Ground(
                        new Vector2(left + dx, top + edgeY)).X) - origin.X,
                        wallTop - 1, new Color("#63452f"));
        }
    }

    private static void PaintRoseWindow(Image canvas, int cx, int cy, int radius)
    {
        Color ink = new("503841"), rim = new("ffe6ac"), shade = new("b07545"), gold = new("edba68"),
            glass = new("20506a"), light = new("5db4bb"), ruby = new("bf4f56");
        for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                float r = MathF.Sqrt(x * x + y * y);
                if (r > radius) continue;
                float petal = (.67f + .27f * MathF.Cos(6 * MathF.Atan2(y, x))) * (radius - 4);
                Color c = r > radius - 1 ? ink : r > radius - 3 ? (x + y < 0 ? rim : shade)
                    : r > radius - 4 ? gold : r <= 2 ? ruby : r <= 3 ? rim
                    : Math.Abs(r - petal) < .9f ? gold : r < petal ? light : glass;
                Put(canvas, cx + x, cy + y, c);
        }
    }

    private static IEnumerable<SouthGableRun> FindSouthGableRuns(bool[] occupied, int cellsWide, int cellsDeep)
    {
        for (int y = 0; y < cellsDeep; y++)
        for (int x = 0; x < cellsWide;)
        {
            if (!occupied[y * cellsWide + x]
                || y + 1 < cellsDeep && occupied[(y + 1) * cellsWide + x])
            {
                x++;
                continue;
            }
            int start = x++;
            while (x < cellsWide && occupied[y * cellsWide + x]
                && (y + 1 == cellsDeep || !occupied[(y + 1) * cellsWide + x])) x++;
            yield return new SouthGableRun(start, x - 1, y);
        }
    }

    private static void PaintLowWingEdgeWalls(Image canvas, Image? wall, int[] distances, int stride,
        int[] wingAtPixel, IReadOnlyList<RoofWing> wings, int width, int depth,
        int left, int top, Vector2I origin, int wallRise,
        Func<int, int> lift, int style, bool massingOnly)
    {
        // A mono-pitch roof floats above the wall along its exposed edges. Fill
        // that projected wedge before the shingles are drawn so the ground can
        // never show through beneath the sloping eave.
        for (int y = 1; y <= depth; y++)
        for (int x = 1; x <= width; x++)
        {
            int i = y * stride + x;
            int level = distances[i];
            if (level == 0) continue;
            if (distances[i - 1] > 0 && distances[i + 1] > 0
                && distances[i - stride] > 0 && distances[i + stride] > 0) continue;

            RoofWing wing = wings[wingAtPixel[(y - 1) * width + x - 1]];
            Vector2 ground = TownProjection.Ground(new Vector2(left + x - 1, top + y - 1));
            int screenX = Mathf.RoundToInt(ground.X) - origin.X;
            int wallBase = Mathf.RoundToInt(ground.Y) - origin.Y - wallRise;
            int roofEdge = wallBase - TownProjection.ScreenHeight(lift(level));
            int localX = x - 1 - wing.SupportX * Tile;
            int localY = y - 1 - wing.SupportY * Tile;
            for (int py = roofEdge + 1; py <= wallBase; py++)
            {
                Color color = massingOnly ? TownMassingPalette.Side : Sample(wall, localX * 2 + style * 3,
                    localY * 2 + (py - roofEdge) * 2, new Color("#b8a681"));
                if (color.A <= 0) color = new Color("#b8a681");
                Put(canvas, screenX, py, color);
            }
        }
    }

    private static void StampFeatures(Image canvas, TownStructure structure, TownBuildingMaterials materials,
        int[] distances, int stride, List<RoofWing> wings, int left, int top, Vector2I origin,
        int wallRise, Func<int, int> lift, float snow)
    {
        // The lowered attachment is a simple lean-to plane. Keep the primary
        // mass as the single source of rooftop furniture and silhouettes.
        if (structure.LowWing) return;
        var use = structure.Building.Use;
        var primary = wings.MaxBy(w => w.Width * w.Depth);
        // Fit accessories independently on each wing; a bounding-box midpoint can
        // lie in a courtyard. Paint farther roofs' furniture first.
        foreach (var wing in wings.OrderBy(w => w.Y + w.Depth))
        {
            int w = wing.Width * Tile, d = wing.Depth * Tile;
            if (w < 55 || d < 55) continue;
            bool main = wing == primary;
            bool ridgeEastWest = wing.Width >= wing.Depth && !wing.FrontCrossGable;
            string? feature = (use, main) switch
            {
                (Layout.BuildingUse.Hall, true) => "guild_clock",
                (Layout.BuildingUse.Shrine, true) => "chapel_belfry",
                (Layout.BuildingUse.Guardhouse, true) => "corner_turret",
                (Layout.BuildingUse.Inn, true) => "long_clerestory",
                (Layout.BuildingUse.Shop, true) => "civic_dormer",
                (Layout.BuildingUse.Storehouse or Layout.BuildingUse.Workshop, true) => "civic_dormer",
                _ when structure.Style % 4 == 0 => null,
                _ => "civic_dormer",
            };
            // Roof fixtures belong on the south-facing pitch. With a north–south
            // ridge the visible architectural face is the street gable, handled
            // separately with seated attic vents.
            if (!ridgeEastWest || structure.Building.IsPlazaFront) feature = null;
            // Let trade landmarks rise above the ridge where there is room.
            // Keep their silhouette out of the chimney and the rear street.
            if (main && use == Layout.BuildingUse.Shop && w >= 128 && d >= 96)
            {
                using var lantern = TownRoofLantern.Draw(structure.Building.Trade, snow);
                int chimneyGap = ridgeEastWest ? w*3/10 : w/4;
                int shift = Math.Max(0, 46-chimneyGap);
                int anchor = w/2 + (structure.Style%2 == 0 ? -shift : shift);
                if (Place(lantern,anchor,d*7/10+9,"roof_lantern")) feature=null;
            }
            if (feature == "civic_dormer" && w >= 128 && d >= 96 && structure.Style % 3 != 0)
                feature = "shop_crossgable";
            if (feature is not null && materials.Get(feature) is { } part && w >= part.GetWidth() + 8)
            {
                if (feature != "long_clerestory" || d >= part.GetHeight() * 2 + 32)
                {
                // Roof furniture sits uphill from the eaves. Long clerestories
                // are scaled down so they read as dormers, not a second storey
                // laid across the front pitch.
                using var fitted = (Image)part.Duplicate();
                    bool broadPitch = w >= 192 && d >= 128 && feature is "shop_crossgable" or "civic_dormer";
                    int featureWidth = Math.Max(1, broadPitch ? part.GetWidth() : part.GetWidth() * 3 / 4);
                    int featureHeight = Math.Max(1, TownProjection.ScreenHeight(broadPitch ? part.GetHeight() : part.GetHeight() * 3 / 4));
                    fitted.Resize(featureWidth, featureHeight, feature is "civic_dormer" or "shop_crossgable"
                    ? Image.Interpolation.Bilinear : Image.Interpolation.Nearest);
                    if (feature == "civic_dormer" || feature == "shop_crossgable")
                {
                    // Match the little roof to its parent pitch, leaving the brass and
                    // lit glass alone. Each slate tone keeps its relative brightness.
                    Color dark = new("#433448");
                    Color bright = new(structure.RoofMaterial switch
                    {
                        "terracotta" => "#ffa782", "slate" => "#9dc9ed", _ => "#e5bd80"
                    });
                    for (int y = 0; y < featureHeight; y++)
                    for (int x = 0; x < featureWidth; x++)
                    {
                        Color tile = fitted.GetPixel(x, y);
                                if (feature == "shop_crossgable"
                                    ? tile.R < tile.G * 1.42f || y > featureHeight * .65f
                                    : tile.B < tile.R + .06f) continue;
                        Color tint = dark.Lerp(bright, tile.G);
                        tint.A = tile.A;
                        fitted.SetPixel(x, y, tint);
                    }
                }
                if (snow > .15f && feature is "shop_crossgable" or "civic_dormer" or "long_clerestory")
                    FrostCap(fitted,snow);
                int sideRoom = Math.Max(8, Math.Min(d / 4, 24));
                int uphill = Math.Clamp(d / 2 + sideRoom, 1, d - 2);
                    if (feature is "civic_dormer" or "shop_crossgable")
                        uphill = Math.Min(d - 9, d * 4 / 5);
                Place(fitted, w / 2, uphill, feature);
                }
            }
            if (main && w >= 86 && !structure.Building.IsPlazaFront)
            {
                using var projected = TownRoofStack.Draw(structure);
                // Snow rests on the projecting stack ledge, clear of the flue.
                if (snow > .15f)
                    for (int col = 1; col < projected.GetWidth()-1; col++)
                    for (int row = 10; row < 13; row++)
                        projected.SetPixel(col,row,projected.GetPixel(col,row).Lerp(
                            row < 12 ? new Color(.96f,.97f,.93f) : new Color(.62f,.74f,.84f), snow));
                int chimneyX = ridgeEastWest ? w * (structure.Style % 2 == 0 ? 4 : 1) / 5
                    : w * (structure.Style % 2 == 0 ? 3 : 1) / 4;
                int chimneyY = ridgeEastWest ? d * 3 / 5 : d * (2 + structure.Style % 3) / 7;
                Place(projected, chimneyX, chimneyY);
            }

            bool Place(Image part, int localX, int localY, string? light = null)
            {
                int px = wing.X * Tile + localX, py = wing.Y * Tile + localY;
                py = Math.Clamp(py, wing.Y * Tile + 1, (wing.Y + wing.Depth) * Tile - 2);
                Vector2 ground = TownProjection.Ground(new Vector2(left + px, top + py));
                int x = Mathf.RoundToInt(ground.X) - origin.X;
                int y = Mathf.RoundToInt(ground.Y) - origin.Y - wallRise
                    - TownProjection.ScreenHeight(lift(distances[(py + 1) * stride + px + 1]));
                int rear = (top + wing.Y * Tile) * 22 / 32;
                if (y + origin.Y - part.GetHeight() < rear - structure.BackClearance * 22 + 6
                    || y < part.GetHeight()) return false;
                TownRoofStack.Seat(canvas, part, x, y);
                Stamp(canvas, part, x, y);
                if (light is "civic_dormer" or "shop_crossgable")
                    structure.Windows?.Capture(canvas, new Rect2I(
                        x - part.GetWidth() / 2, y - part.GetHeight() * 45 / 100,
                        part.GetWidth(), part.GetHeight() / 3), light);
                if (light == "roof_lantern")
                    structure.Windows?.Capture(canvas, new Rect2I(x-19,y-27,39,18), "gallery");
                return true;
            }
        }
    }

    // The fitted copy belongs to this roof. Follow its upper silhouette
    // without painting through the transparent cutout or the window below.
    private static void FrostCap(Image part, float depth)
    {
        int w = part.GetWidth(), h = part.GetHeight();
        for (int x = 1; x < w-1; x++)
        {
            int y = 0;
            while (y < h/2 && part.GetPixel(x,y).A < .75f) y++;
            int cap = Math.Min(h/2-y,Mathf.RoundToInt((3+h*.13f)*depth));
            for (int j=0;j<cap;j++)
            {
                var source = part.GetPixel(x,y+j);
                if (source.A < .75f) break;
                var c = j==cap-1 ? new Color(.45f,.59f,.75f) :
                    x<w/2 || j<2 ? new Color(.98f,.98f,.93f) : new Color(.74f,.84f,.94f);
                c.A = source.A;
                part.SetPixel(x,y+j,source.Lerp(c,Math.Min(.91f,depth*1.6f)));
            }
        }
    }

    private static void Stamp(Image canvas, Image? part, int x, int baseline)
    {
        if (part is null || baseline <= 0) return;
        Vector2I size = part.GetSize();
        canvas.BlendRect(part, new Rect2I(Vector2I.Zero, size), new Vector2I(x - size.X / 2, baseline - size.Y));
    }

    private static Color Sample(Image? material, int x, int y, Color fallback) =>
        material is null ? fallback : material.GetPixel(Mathf.PosMod(x, material.GetWidth()),
            Mathf.PosMod(y, material.GetHeight()));

    private static Color Light(Color color, float brightness) => new(
        Mathf.Clamp(color.R * brightness, 0f, 1f), Mathf.Clamp(color.G * brightness, 0f, 1f),
        Mathf.Clamp(color.B * brightness, 0f, 1f), color.A);

    private static void Put(Image canvas, int x, int y, Color pixel)
    {
        if ((uint)x < (uint)canvas.GetWidth() && (uint)y < (uint)canvas.GetHeight())
            canvas.SetPixel(x, y, pixel);
    }
}

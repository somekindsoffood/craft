import Foundation
import CoreGraphics
import ImageIO
import UniformTypeIdentifiers
import Vision
import CoreImage

struct RGB {
    var r: Float
    var g: Float
    var b: Float
}

struct PlotSpec {
    let name: String
    /// The point that is unambiguously inside this tile's top face.  Cropping
    /// around a centre (instead of using the gaps in the source sheet as
    /// boundaries) is important because the tile bevel, shadows, and tall
    /// decorations can cross those gaps.
    let centerX: Int
    let centerY: Int
}

let arguments = CommandLine.arguments
guard arguments.count >= 3 else {
    fputs("usage: SplitPlots <input.png> <output-directory>\n", stderr)
    exit(2)
}

let inputPath = arguments[1]
let outputDirectory = arguments[2]

guard let source = CGImageSourceCreateWithURL(URL(fileURLWithPath: inputPath) as CFURL, nil),
      let image = CGImageSourceCreateImageAtIndex(source, 0, nil) else {
    fputs("unable to load input image\n", stderr)
    exit(3)
}

let width = image.width
let height = image.height
let colorSpace = CGColorSpaceCreateDeviceRGB()
var sourcePixels = [UInt8](repeating: 0, count: width * height * 4)
guard let sourceContext = CGContext(data: &sourcePixels,
                                    width: width,
                                    height: height,
                                    bitsPerComponent: 8,
                                    bytesPerRow: width * 4,
                                    space: colorSpace,
                                    bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else {
    fputs("unable to create source bitmap\n", stderr)
    exit(4)
}
sourceContext.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))

// These are deliberately overlapping crops.  The source sheet is a rendered
// scene, not a regular sprite atlas: bevels, shadows, mountains and trees can
// extend into the nominal gap between two tiles.  The foreground instance
// containing each centre point below selects the complete tile from the
// overlapping crop.
let plots = [
    PlotSpec(name: "plot_grassland", centerX: 320, centerY: 285),
    PlotSpec(name: "plot_sandy_waste", centerX: 790, centerY: 285),
    PlotSpec(name: "plot_forest", centerX: 1270, centerY: 275),
    PlotSpec(name: "plot_mountain", centerX: 1740, centerY: 285),
    PlotSpec(name: "plot_river", centerX: 320, centerY: 755),
    PlotSpec(name: "plot_shallow_water", centerX: 790, centerY: 755),
    PlotSpec(name: "plot_dirt_path", centerX: 1270, centerY: 755),
    PlotSpec(name: "plot_deep_water", centerX: 1740, centerY: 755),
    PlotSpec(name: "plot_ice", centerX: 320, centerY: 1245),
    PlotSpec(name: "plot_snow", centerX: 790, centerY: 1245),
    PlotSpec(name: "plot_dunes", centerX: 1270, centerY: 1245),
    PlotSpec(name: "plot_desert", centerX: 1740, centerY: 1245),
    PlotSpec(name: "plot_flower_meadow", centerX: 320, centerY: 1730),
    PlotSpec(name: "plot_marsh", centerX: 790, centerY: 1730),
    PlotSpec(name: "plot_lake", centerX: 1270, centerY: 1730),
    PlotSpec(name: "plot_volcanic", centerX: 1740, centerY: 1730)
]

let columnCenters = [320, 790, 1270, 1740]
let rowCenters = [285, 755, 1245, 1730]
// Separators follow the actual dark gaps in this rendered sheet.  They are not
// the arithmetic midpoints: the rows have slightly different visual heights.
let columnSeparators = [0, 555, 1030, 1505, 2048]
let rowSeparators = [0, 517, 978, 1450, 2048]
let columnSilhouettes = [
    (left: 87, right: 548),
    (left: 560, right: 1021),
    (left: 1032, right: 1496),
    (left: 1505, right: 1969)
]
let rowSilhouettes = [
    (top: 57, upper: 166, lower: 406, bottom: 516),
    (top: 519, upper: 635, lower: 872, bottom: 979),
    (top: 979, upper: 1093, lower: 1342, bottom: 1451),
    (top: 1449, upper: 1561, lower: 1810, bottom: 1930)
]
let freeformPlots: Set<String> = ["plot_forest", "plot_mountain", "plot_volcanic"]

func cellBounds(for value: Int, centers: [Int], separators: [Int], limit: Int) -> (Int, Int) {
    guard let index = centers.enumerated().min(by: {
        abs($0.element - value) < abs($1.element - value)
    })?.offset else {
        return (0, limit)
    }
    return (separators[index], separators[index + 1])
}

func contains(_ pointX: Int, _ pointY: Int, polygon: [(Int, Int)]) -> Bool {
    var inside = false
    var previous = polygon.count - 1
    for current in polygon.indices {
        let (currentX, currentY) = polygon[current]
        let (previousX, previousY) = polygon[previous]
        if (currentY > pointY) != (previousY > pointY) {
            let intersectionX = Double(previousX - currentX) * Double(pointY - currentY) /
                Double(previousY - currentY) + Double(currentX)
            if Double(pointX) < intersectionX { inside.toggle() }
        }
        previous = current
    }
    return inside
}

func pixel(_ x: Int, _ yTop: Int) -> RGB {
    // CGContext draws the source into our buffer with the image's visual top
    // row at index 0 for this bitmap setup; keep crop coordinates top-origin.
    let index = (yTop * width + x) * 4
    return RGB(r: Float(sourcePixels[index]), g: Float(sourcePixels[index + 1]), b: Float(sourcePixels[index + 2]))
}

func distance(_ lhs: RGB, _ rhs: RGB) -> Float {
    let dr = lhs.r - rhs.r
    let dg = lhs.g - rhs.g
    let db = lhs.b - rhs.b
    return sqrt(dr * dr + dg * dg + db * db)
}

func luminance(_ color: RGB) -> Float {
    return color.r * 0.299 + color.g * 0.587 + color.b * 0.114
}

func visionForegroundMask(_ rawPixels: [UInt8], width: Int, height: Int,
                          targetX: Int, targetY: Int) -> [Bool]? {
    let data = Data(rawPixels)
    guard let provider = CGDataProvider(data: data as CFData),
          let cropImage = CGImage(width: width, height: height,
                                  bitsPerComponent: 8, bitsPerPixel: 32,
                                  bytesPerRow: width * 4,
                                  space: CGColorSpaceCreateDeviceRGB(),
                                  bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.last.rawValue),
                                  provider: provider, decode: nil,
                                  shouldInterpolate: true, intent: .defaultIntent) else {
        return nil
    }

    let request = VNGenerateForegroundInstanceMaskRequest()
    let handler = VNImageRequestHandler(cgImage: cropImage)
    do {
        try handler.perform([request])
        guard let observation = request.results?.first else { return nil }

        var selectedInstance: Int?
        var selectedContainsTarget = false
        var selectedDistance = CGFloat.greatestFiniteMagnitude
        var selectedArea = -1
        let ciContext = CIContext(options: [.cacheIntermediates: false])
        for instance in observation.allInstances {
            let maskBuffer = try observation.generateScaledMaskForImage(
                forInstances: IndexSet(integer: instance), from: handler)
            let maskCI = CIImage(cvPixelBuffer: maskBuffer)
            guard let maskImage = ciContext.createCGImage(maskCI,
                from: CGRect(x: 0, y: 0, width: width, height: height)) else { continue }
            var maskPixels = [UInt8](repeating: 0, count: width * height * 4)
            guard let maskContext = CGContext(data: &maskPixels, width: width, height: height,
                                               bitsPerComponent: 8, bytesPerRow: width * 4,
                                               space: CGColorSpaceCreateDeviceRGB(),
                                               bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { continue }
            maskContext.draw(maskImage, in: CGRect(x: 0, y: 0, width: width, height: height))
            var count = 0
            var sumX = 0
            var sumY = 0
            for index in stride(from: 0, to: maskPixels.count, by: 4) {
                if maskPixels[index] > 127 {
                    let pixelIndex = index / 4
                    sumX += pixelIndex % width
                    sumY += pixelIndex / width
                    count += 1
                }
            }
            guard count > 0 else { continue }
            let targetIndex = targetY * width + targetX
            let containsTarget = targetX >= 0 && targetY >= 0 && targetX < width && targetY < height &&
                maskPixels[targetIndex * 4] > 127
            let centroidX = CGFloat(sumX) / CGFloat(count)
            let centroidY = CGFloat(sumY) / CGFloat(count)
            let dx = centroidX - CGFloat(targetX)
            let dy = centroidY - CGFloat(targetY)
            let centroidDistance = sqrt(dx * dx + dy * dy)
            let shouldSelect: Bool
            if containsTarget != selectedContainsTarget {
                shouldSelect = containsTarget
            } else if centroidDistance != selectedDistance {
                shouldSelect = centroidDistance < selectedDistance
            } else {
                shouldSelect = count > selectedArea
            }
            if shouldSelect {
                selectedInstance = instance
                selectedContainsTarget = containsTarget
                selectedDistance = centroidDistance
                selectedArea = count
            }
        }
        guard let selected = selectedInstance else { return nil }
        let maskBuffer = try observation.generateScaledMaskForImage(
            forInstances: IndexSet(integer: selected), from: handler)
        let maskCI = CIImage(cvPixelBuffer: maskBuffer)
        guard let maskImage = ciContext.createCGImage(maskCI,
            from: CGRect(x: 0, y: 0, width: width, height: height)) else { return nil }
        var maskPixels = [UInt8](repeating: 0, count: width * height * 4)
        guard let maskContext = CGContext(data: &maskPixels, width: width, height: height,
                                           bitsPerComponent: 8, bytesPerRow: width * 4,
                                           space: CGColorSpaceCreateDeviceRGB(),
                                           bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        maskContext.draw(maskImage, in: CGRect(x: 0, y: 0, width: width, height: height))
        var result = [Bool](repeating: false, count: width * height)
        for index in 0..<result.count {
            result[index] = maskPixels[index * 4] > 32
        }
        return result
    } catch {
        fputs("Vision foreground segmentation failed: \(error)\n", stderr)
        return nil
    }
}

func makeTransparentCrop(_ spec: PlotSpec) -> (pixels: [UInt8], width: Int, height: Int, bbox: CGRect)? {
    // A generous overlap preserves the complete bevel, underside, shadows and
    // any tall decoration that protrudes beyond the nominal atlas cell.
    let halfCropWidth = 370
    let halfCropHeight = 370
    let x0 = max(0, spec.centerX - halfCropWidth)
    let y0 = max(0, spec.centerY - halfCropHeight)
    let x1 = min(width, spec.centerX + halfCropWidth)
    let y1 = min(height, spec.centerY + halfCropHeight)
    let cropWidth = x1 - x0
    let cropHeight = y1 - y0
    if cropWidth <= 0 || cropHeight <= 0 { return nil }

    var pixels = [UInt8](repeating: 0, count: cropWidth * cropHeight * 4)
    var rawPixels = [UInt8](repeating: 0, count: cropWidth * cropHeight * 4)
    for y in 0..<cropHeight {
        for x in 0..<cropWidth {
            let color = pixel(x0 + x, y0 + y)
            let index = (y * cropWidth + x) * 4
            rawPixels[index] = UInt8(max(0, min(255, Int(color.r))))
            rawPixels[index + 1] = UInt8(max(0, min(255, Int(color.g))))
            rawPixels[index + 2] = UInt8(max(0, min(255, Int(color.b))))
            rawPixels[index + 3] = 255
        }
    }
    let targetX = spec.centerX - x0
    let targetY = spec.centerY - y0
    let visionMask = visionForegroundMask(rawPixels, width: cropWidth, height: cropHeight,
                                         targetX: targetX, targetY: targetY)
    var borderColors = [RGB]()
    for x in 0..<cropWidth {
        borderColors.append(pixel(x0 + x, y0))
        borderColors.append(pixel(x0 + x, y1 - 1))
    }
    for y in 1..<(cropHeight - 1) {
        borderColors.append(pixel(x0, y0 + y))
        borderColors.append(pixel(x1 - 1, y0 + y))
    }
    let background = RGB(
        r: borderColors.map(\.r).reduce(0, +) / Float(borderColors.count),
        g: borderColors.map(\.g).reduce(0, +) / Float(borderColors.count),
        b: borderColors.map(\.b).reduce(0, +) / Float(borderColors.count))

    func backgroundCandidate(_ color: RGB) -> Bool {
        let luma = luminance(color)
        return distance(color, background) < 27 && luma < 125
    }

    var remove = [Bool](repeating: false, count: cropWidth * cropHeight)
    var visited = [Bool](repeating: false, count: cropWidth * cropHeight)
    var queue = [(Int, Int)]()
    func enqueue(_ x: Int, _ y: Int) {
        if x < 0 || y < 0 || x >= cropWidth || y >= cropHeight { return }
        let index = y * cropWidth + x
        if visited[index] { return }
        visited[index] = true
        if backgroundCandidate(pixel(x0 + x, y0 + y)) {
            remove[index] = true
            queue.append((x, y))
        }
    }
    for x in 0..<cropWidth {
        enqueue(x, 0)
        enqueue(x, cropHeight - 1)
    }
    for y in 1..<(cropHeight - 1) {
        enqueue(0, y)
        enqueue(cropWidth - 1, y)
    }
    var cursor = 0
    let directions = [(1, 0), (-1, 0), (0, 1), (0, -1)]
    while cursor < queue.count {
        let (x, y) = queue[cursor]
        cursor += 1
        for (dx, dy) in directions {
            enqueue(x + dx, y + dy)
        }
    }

    // Neighboring rows overlap slightly because the rendered tiles have depth
    // and shadows. Retain only the largest foreground component in this cell;
    // that is the tile itself, while tips from adjacent cells are separate.
    var foregroundVisited = [Bool](repeating: false, count: cropWidth * cropHeight)
    var largestComponent = [Int]()
    let componentDirections = [
        (1, 0), (-1, 0), (0, 1), (0, -1),
        (1, 1), (1, -1), (-1, 1), (-1, -1)
    ]
    for startY in 0..<cropHeight {
        for startX in 0..<cropWidth {
            let startIndex = startY * cropWidth + startX
            if remove[startIndex] || foregroundVisited[startIndex] { continue }
            foregroundVisited[startIndex] = true
            var component = [startIndex]
            var componentCursor = 0
            while componentCursor < component.count {
                let current = component[componentCursor]
                componentCursor += 1
                let x = current % cropWidth
                let y = current / cropWidth
                for (dx, dy) in componentDirections {
                    let nx = x + dx
                    let ny = y + dy
                    if nx < 0 || ny < 0 || nx >= cropWidth || ny >= cropHeight { continue }
                    let next = ny * cropWidth + nx
                    if remove[next] || foregroundVisited[next] { continue }
                    foregroundVisited[next] = true
                    component.append(next)
                }
            }
            if component.count > largestComponent.count {
                largestComponent = component
            }
        }
    }
    var keep = [Bool](repeating: false, count: cropWidth * cropHeight)
    for index in largestComponent { keep[index] = true }
    var finalMask = visionMask ?? keep

    // Vision can merge two tiles whose tips/shadows touch into one foreground
    // instance.  Assign every source pixel to the nearest known tile centre;
    // this removes the neighbour while keeping the full half of each overlap
    // that belongs to the requested tile.  These mid-lines also correct the
    // old row cuts, which were 12-15 pixels too high on this sheet.
    let (cellX0, cellX1) = cellBounds(for: spec.centerX, centers: columnCenters,
                                     separators: columnSeparators, limit: width)
    let (cellY0, cellY1) = cellBounds(for: spec.centerY, centers: rowCenters,
                                     separators: rowSeparators, limit: height)
    for y in 0..<cropHeight {
        for x in 0..<cropWidth {
            let sourceX = x0 + x
            let sourceY = y0 + y
            if sourceX < cellX0 || sourceX >= cellX1 || sourceY < cellY0 || sourceY >= cellY1 {
                finalMask[y * cropWidth + x] = false
            }
        }
    }

    let boundedMask = finalMask
    let separationRadius = 2
    var separatedMask = [Bool](repeating: false, count: cropWidth * cropHeight)
    if cropWidth > separationRadius * 2 && cropHeight > separationRadius * 2 {
        for y in separationRadius..<(cropHeight - separationRadius) {
            for x in separationRadius..<(cropWidth - separationRadius) {
                var survives = true
                for stepY in -separationRadius...separationRadius where survives {
                    for stepX in -separationRadius...separationRadius {
                        if !boundedMask[(y + stepY) * cropWidth + x + stepX] {
                            survives = false
                            break
                        }
                    }
                }
                separatedMask[y * cropWidth + x] = survives
            }
        }
    }

    // A Vision instance can still contain a disconnected fragment of the tile
    // above or below. Retain the connected component containing this tile's
    // centre (or the closest component if the precise centre was omitted).
    var componentVisited = [Bool](repeating: false, count: cropWidth * cropHeight)
    var selectedComponent = [Int]()
    var selectedContainsTarget = false
    var selectedDistanceSquared = Int.max
    let finalDirections = [
        (1, 0), (-1, 0), (0, 1), (0, -1),
        (1, 1), (1, -1), (-1, 1), (-1, -1)
    ]
    for startY in 0..<cropHeight {
        for startX in 0..<cropWidth {
            let startIndex = startY * cropWidth + startX
            if !separatedMask[startIndex] || componentVisited[startIndex] { continue }
            componentVisited[startIndex] = true
            var component = [startIndex]
            var componentCursor = 0
            var containsTarget = false
            var closestDistanceSquared = Int.max
            while componentCursor < component.count {
                let current = component[componentCursor]
                componentCursor += 1
                let x = current % cropWidth
                let y = current / cropWidth
                if x == targetX && y == targetY { containsTarget = true }
                let dx = x - targetX
                let dy = y - targetY
                closestDistanceSquared = min(closestDistanceSquared, dx * dx + dy * dy)
                for (stepX, stepY) in finalDirections {
                    let nextX = x + stepX
                    let nextY = y + stepY
                    if nextX < 0 || nextY < 0 || nextX >= cropWidth || nextY >= cropHeight { continue }
                    let next = nextY * cropWidth + nextX
                    if !separatedMask[next] || componentVisited[next] { continue }
                    componentVisited[next] = true
                    component.append(next)
                }
            }
            let shouldSelect: Bool
            if containsTarget != selectedContainsTarget {
                shouldSelect = containsTarget
            } else if closestDistanceSquared != selectedDistanceSquared {
                shouldSelect = closestDistanceSquared < selectedDistanceSquared
            } else {
                shouldSelect = component.count > selectedComponent.count
            }
            if shouldSelect {
                selectedComponent = component
                selectedContainsTarget = containsTarget
                selectedDistanceSquared = closestDistanceSquared
            }
        }
    }
    finalMask = [Bool](repeating: false, count: cropWidth * cropHeight)
    for index in selectedComponent {
        let x = index % cropWidth
        let y = index / cropWidth
        for stepY in -separationRadius...separationRadius {
            for stepX in -separationRadius...separationRadius {
                let recoveredX = x + stepX
                let recoveredY = y + stepY
                if recoveredX < 0 || recoveredY < 0 || recoveredX >= cropWidth || recoveredY >= cropHeight { continue }
                let recovered = recoveredY * cropWidth + recoveredX
                if boundedMask[recovered] { finalMask[recovered] = true }
            }
        }
    }
    if !freeformPlots.contains(spec.name),
       let columnIndex = columnCenters.firstIndex(of: spec.centerX),
       let rowIndex = rowCenters.firstIndex(of: spec.centerY) {
        let horizontal = columnSilhouettes[columnIndex]
        let vertical = rowSilhouettes[rowIndex]
        let middleX = (horizontal.left + horizontal.right) / 2
        let polygon = [
            (middleX, vertical.top),
            (horizontal.right, vertical.upper),
            (horizontal.right, vertical.lower),
            (middleX, vertical.bottom),
            (horizontal.left, vertical.lower),
            (horizontal.left, vertical.upper)
        ]
        for y in 0..<cropHeight {
            for x in 0..<cropWidth where !contains(x0 + x, y0 + y, polygon: polygon) {
                finalMask[y * cropWidth + x] = false
            }
        }
    }
    if spec.name == "plot_volcanic" {
        for y in 0..<cropHeight where y0 + y > 1860 {
            for x in 0..<cropWidth {
                let color = pixel(x0 + x, y0 + y)
                if color.r > 165 && color.g > 165 && color.b > 165 {
                    finalMask[y * cropWidth + x] = false
                }
            }
        }
    }
    var minX = cropWidth
    var minY = cropHeight
    var maxX = -1
    var maxY = -1
    for y in 0..<cropHeight {
        for x in 0..<cropWidth {
            let sourceColor = pixel(x0 + x, y0 + y)
            let index = y * cropWidth + x
            let alpha: UInt8 = finalMask[index] ? 255 : 0
            let outputIndex = index * 4
            pixels[outputIndex] = UInt8(max(0, min(255, Int(sourceColor.r))))
            pixels[outputIndex + 1] = UInt8(max(0, min(255, Int(sourceColor.g))))
            pixels[outputIndex + 2] = UInt8(max(0, min(255, Int(sourceColor.b))))
            pixels[outputIndex + 3] = alpha
            if alpha > 0 {
                minX = min(minX, x)
                minY = min(minY, y)
                maxX = max(maxX, x)
                maxY = max(maxY, y)
            }
        }
    }
    if maxX < minX || maxY < minY { return nil }
    return (pixels, cropWidth, cropHeight,
            CGRect(x: minX, y: minY, width: maxX - minX + 1, height: maxY - minY + 1))
}

func makeImage(_ crop: (pixels: [UInt8], width: Int, height: Int, bbox: CGRect), canvasSize: Int = 512) -> CGImage? {
    let bbox = crop.bbox
    let maxContent = CGFloat(canvasSize - 24)
    let scale = min(maxContent / bbox.width, maxContent / bbox.height)
    let drawWidth = max(1, Int((bbox.width * scale).rounded()))
    let drawHeight = max(1, Int((bbox.height * scale).rounded()))
    let sourceRowBytes = crop.width * 4
    let sourceData = Data(crop.pixels)
    guard let provider = CGDataProvider(data: sourceData as CFData),
          let sourceImage = CGImage(width: crop.width, height: crop.height,
                                    bitsPerComponent: 8, bitsPerPixel: 32,
                                    bytesPerRow: sourceRowBytes,
                                    space: CGColorSpaceCreateDeviceRGB(),
                                    bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.last.rawValue),
                                    provider: provider, decode: nil,
                                    shouldInterpolate: true, intent: .defaultIntent) else {
        return nil
    }

    var outputPixels = [UInt8](repeating: 0, count: canvasSize * canvasSize * 4)
    guard let context = CGContext(data: &outputPixels,
                                  width: canvasSize,
                                  height: canvasSize,
                                  bitsPerComponent: 8,
                                  bytesPerRow: canvasSize * 4,
                                  space: CGColorSpaceCreateDeviceRGB(),
                                  bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else {
        return nil
    }
    let drawX = (canvasSize - drawWidth) / 2
    let drawY = (canvasSize - drawHeight) / 2
    context.interpolationQuality = .high
    context.draw(sourceImage,
                 in: CGRect(x: CGFloat(drawX), y: CGFloat(canvasSize - drawY - drawHeight),
                            width: CGFloat(drawWidth), height: CGFloat(drawHeight)),
                 byTiling: false)
    guard let outputImage = context.makeImage() else { return nil }
    return outputImage
}

try FileManager.default.createDirectory(atPath: outputDirectory, withIntermediateDirectories: true)
for plot in plots {
    guard let crop = makeTransparentCrop(plot), let outputImage = makeImage(crop) else {
        fputs("failed: \(plot.name)\n", stderr)
        continue
    }
    let outputURL = URL(fileURLWithPath: outputDirectory).appendingPathComponent("\(plot.name).png")
    guard let destination = CGImageDestinationCreateWithURL(outputURL as CFURL,
                                                             UTType.png.identifier as CFString, 1, nil) else {
        fputs("failed to create destination: \(plot.name)\n", stderr)
        continue
    }
    CGImageDestinationAddImage(destination, outputImage, [kCGImagePropertyPNGDictionary: [kCGImagePropertyPNGInterlaceType: 0]] as CFDictionary)
    if CGImageDestinationFinalize(destination) {
        print("created \(outputURL.path)")
    } else {
        fputs("failed to write: \(plot.name)\n", stderr)
    }
}

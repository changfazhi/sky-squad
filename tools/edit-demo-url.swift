import AppKit
import CoreText
let fontURL = URL(fileURLWithPath: CommandLine.arguments[1])
CTFontManagerRegisterFontsForURL(fontURL as CFURL, .process, nil)
let text = "github.com/changfazhi/sky-squad"
let w = 1920, h = 140
let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
NSGraphicsContext.saveGraphicsState()
NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
let font = NSFont(name: "PixelifySans-Regular", size: 64) ?? NSFont(name: "Pixelify Sans", size: 64) ?? NSFont.boldSystemFont(ofSize: 64)
let para = NSMutableParagraphStyle(); para.alignment = .center
let rect = NSRect(x: 0, y: 30, width: w, height: 90)
let outline: [NSAttributedString.Key: Any] = [.font: font, .paragraphStyle: para, .strokeColor: NSColor(red: 0.03, green: 0.03, blue: 0.06, alpha: 1), .strokeWidth: 12, .foregroundColor: NSColor.clear]
let fill: [NSAttributedString.Key: Any] = [.font: font, .paragraphStyle: para, .foregroundColor: NSColor(red: 1, green: 0.81, blue: 0.23, alpha: 1)]
(text as NSString).draw(in: rect, withAttributes: outline)
(text as NSString).draw(in: rect, withAttributes: fill)
NSGraphicsContext.restoreGraphicsState()
try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: CommandLine.arguments[2]))
print(font.fontName)

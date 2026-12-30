using System;
using System.Text.Json;
using System.IO;
using Solar;
var parts=Compartment.Layout();
var deck=Compartment.Deck();
var robot=Compartment.Drone();
if(robot.FindAll(p=>p.tag=="injector").Count!=3||!robot.Exists(p=>p.tag=="sensor"))throw new Exception("Invalid nano-tool");
if(deck.Count<90||!deck.Exists(x=>x.tag=="windlass")||!deck.Exists(x=>x.tag=="socket"))throw new Exception("Weather deck missing repair hardware");
// TRS applies bank about Z before yaw. The local height of a horizontal rope or gun
// measures its length, not its clearance above the hull.
static float Rise(Fitting p){
    float bank=p.bank*MathF.PI/180;
    return .5f*(MathF.Abs(MathF.Cos(bank))*p.h+MathF.Abs(MathF.Sin(bank))*p.w);
}
foreach(var p in deck)if(p.y-Rise(p)<1.98f||Math.Abs(p.x)>3.83f||p.w<=0||p.d<=0||p.h<=0)throw new Exception("Deck clearance: "+p.tag);
if(parts.FindAll(f=>f.tag=="pressure bottle").Count!=12||parts.FindAll(f=>f.tag=="station pad").Count!=8)throw new Exception("Missing oxygen banks or gun stations");
if(deck.FindAll(f=>f.tag=="rose spoke").Count!=16||deck.FindAll(f=>f.tag=="lookout pedestal").Count!=4)throw new Exception("Deck compass and lookout stations must match use points");
if(parts.Exists(f=>f.y+f.h*.5f>.12f && Math.Abs(f.x)<2.2f && Math.Abs(f.z)<15.7f && f.tag!="battery"))throw new Exception("Centre aisle blocked");
if(parts.Count<100||!parts.Exists(x=>x.tag=="bulkhead")||!parts.Exists(x=>x.tag=="hatch"))throw new Exception("Incomplete cabin");
foreach(var plank in parts)if(plank.w<=0||plank.d<=0||plank.h<=0||string.IsNullOrWhiteSpace(plank.surface))throw new Exception("Invalid part");
var path=Path.GetFullPath(args[0]);Directory.CreateDirectory(Path.GetDirectoryName(path));
File.WriteAllText(path,JsonSerializer.Serialize(parts,new JsonSerializerOptions{IncludeFields=true}));
File.WriteAllText(Path.Combine(Path.GetDirectoryName(path),"deck.json"),JsonSerializer.Serialize(deck,new JsonSerializerOptions{IncludeFields=true}));
File.WriteAllText(Path.Combine(Path.GetDirectoryName(path),"robot.json"),JsonSerializer.Serialize(robot,new JsonSerializerOptions{IncludeFields=true}));
Console.WriteLine($"{parts.Count} interior / {deck.Count} weather deck / {robot.Count} robot parts • {path}");

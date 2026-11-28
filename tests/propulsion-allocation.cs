// Doubles for check_propulsion_allocation.py. Production members are injected.
using System;
using System.Collections.Generic;
using ArcanePower;
namespace ProtoBuf {
 public class ProtoContractAttribute : Attribute {}
 public class ProtoMemberAttribute : Attribute { public bool OverwriteList; public ProtoMemberAttribute(int id){} }
}
namespace ArcanePower {
 public class ThermalRotorState { public bool Valid(long id){return true;} }
 public class ThermalRadiatorState { public int RequiredPanels;public bool Valid(long id){return true;} }
}
class Reactor {
 public ThermalReactorState Motion_Thermal=new ThermalReactorState{Mode=ThermalMode.Brayton};
 double spentPropulsionMJ;
 public double Spent{get{return spentPropulsionMJ;}}
 // PRODUCTION_DIVERT
}
class Session {
 readonly ThermalModel Charger=new ThermalModel(),Turbine=new ThermalModel();
 public readonly Dictionary<long,Tuple<object,Func<double,double>>> propulsion=new Dictionary<long,Tuple<object,Func<double,double>>>();
 public ThermalModel ChargerModel{get{return Charger;}}
 public ThermalModel TurbineModel{get{return Turbine;}}
 // PRODUCTION_ALLOCATE
}
static class Program {
 static int checks;
 static void Near(double actual,double expected,string what){checks++;if(Math.Abs(actual-expected)>1e-9)throw new Exception(what+": expected "+expected+", got "+actual);}
 static void True(bool value,string what){checks++;if(!value)throw new Exception(what);}
 class Case {
  public Session S=new Session(); public Reactor R=new Reactor(); public ThermalLoopState Loop=new ThermalLoopState();
  public ThermalConnections Circuit=new ThermalConnections(); public ThermalOutputGrant Grant; public List<double> Offers=new List<double>();
  public Case(double backlogMJ,double grantMJ){
   Loop.ExcessMJ=backlogMJ;
   R.Motion_Thermal.Store.HotMJ=grantMJ;
   Grant=grantMJ<0?null:new ThermalOutputGrant(R.Motion_Thermal,Loop,grantMJ,.8);
   Circuit.Nodes.Add(new ThermalEndpoint{Id=99,Model=S.TurbineModel});
  }
  public void Add(long id,ThermalModel model,Func<double,double> take){
   Circuit.Nodes.Add(new ThermalEndpoint{Id=id,Model=model});
   S.propulsion[id]=Tuple.Create((object)null,(Func<double,double>)(offer=>{Offers.Add(offer);return take(offer);}));
  }
  public void Run(){S.AllocatePropulsion(R,Circuit,Loop,ref Grant);}
 }
 static void Main(){
  const double C=1000.0/60;
  // Backlog first, then live heat; one combined offer.
  var c=new Case(2,30); c.Add(1,c.S.ChargerModel,o=>Math.Min(o,5)); c.Run();
  Near(c.Offers.Count,1,"one offer per charger"); Near(c.Offers[0],C,"charger sees backlog + live up to its rating");
  Near(c.Loop.ExcessMJ,0,"backlog spent first"); Near(c.Loop.RecoveredMW,120,"backlog MW"); Near(c.Loop.DriveInputMW,180,"live MW");
  Near(c.Grant.HeatMJ,27,"turbine keeps the balance"); Near(c.Grant.MaximumMW,27*.8*60*.999999,"electricity forgone");
  Near(c.R.Spent,3,"reactor records live spend");
  // Unused offer returns: backlog stays, live heat stays with the turbine.
  c=new Case(2,30); c.Add(1,c.S.ChargerModel,o=>1); c.Run();
  Near(c.Loop.ExcessMJ,1,"unused backlog returns"); Near(c.Grant.HeatMJ,30,"no live heat taken"); Near(c.Loop.DriveInputMW,0,"no live MW");
  // 1 GW rating, backlog first.
  c=new Case(20,30); c.Add(1,c.S.ChargerModel,o=>o); c.Run();
  Near(c.Offers[0],C,"charger capped from backlog"); Near(c.Loop.ExcessMJ,20-C,"rest of backlog untouched");
  Near(c.Grant.HeatMJ,30,"capped charger needs no live heat");
  c=new Case(1,30); c.Add(1,c.S.ChargerModel,o=>o); c.Run();
  Near(c.Offers[0],C,"charger tops up with live heat"); Near(c.Grant.HeatMJ,30-(C-1),"live share leaves turbine");
  Near(c.Loop.RecoveredMW,60,"charger backlog MW"); Near(c.Loop.DriveInputMW,(C-1)*60,"charger live MW");
  // Cold or stopped reactor: backlog only.
  c=new Case(3,-1); c.Add(1,c.S.ChargerModel,o=>Math.Min(o,1)); c.Run();
  Near(c.Offers[0],3,"stopped reactor offers backlog only"); Near(c.Loop.ExcessMJ,2,"cooldown heat dump");
  True(c.Grant==null,"no grant while stopped");
  c=new Case(0,-1); c.Add(1,c.S.ChargerModel,o=>o); c.Run();
  Near(c.Offers.Count,0,"nothing to offer, no call");
  // Chargers share in circuit order.
  c=new Case(4,30); c.Add(1,c.S.ChargerModel,o=>Math.Min(o,6)); c.Add(2,c.S.ChargerModel,o=>o); c.Run();
  Near(c.Offers[0],C,"first charger"); Near(c.Offers[1],C,"second charger from live heat");
  Near(c.Loop.ExcessMJ,0,"backlog consumed"); Near(c.Grant.HeatMJ,28-C,"turbine balance after both");
  // Misbehaving endpoints cannot overdraw.
  c=new Case(2,30); c.Add(1,c.S.ChargerModel,o=>o+1);
  bool threw=false; try{c.Run();}catch(InvalidOperationException){threw=true;} True(threw,"overdraw rejected");
  c=new Case(2,-1); c.Add(1,c.S.ChargerModel,o=>double.NaN);
  threw=false; try{c.Run();}catch(InvalidOperationException){threw=true;} True(threw,"non-finite rejected");
  Console.WriteLine("PASS: "+checks+" propulsion allocation checks; backlog first, live heat costs turbine output, 1 GW charger rating, cooldown dump, shared circuits, overdraw");
 }
}

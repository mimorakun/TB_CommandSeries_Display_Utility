using System;using System.IO;using System.Linq;
namespace DeviceDesk {
 internal static class LightingReload {
  internal static void ValidateProfile(byte[] p){if(p==null||p.Length!=4||p[0]!=6||p[1]!=4||p[3]<1||p[3]>5||p[2]>=p[3])throw new InvalidDataException("本体のプロファイル状態が不正です。");}
  internal static bool Run(int editedProfile,Func<byte[]> read,Action<byte[]> switchProfile){
   byte[] original=read();ValidateProfile(original);if(original[2]!=editedProfile||original[3]<2)return false;
   byte[] alternate=(byte[])original.Clone();alternate[2]=(byte)((original[2]+1)%original[3]);Exception failure=null;
   try{switchProfile(alternate);byte[] reached=read();ValidateProfile(reached);if(!reached.SequenceEqual(alternate))throw new IOException("照明の再読み込み先を確認できません。");}
   catch(Exception ex){failure=ex;}
   finally{
    bool restored=false;for(int attempt=0;attempt<2&&!restored;attempt++){try{byte[] now=null;try{now=read();}catch(IOException){}if(now==null||!now.SequenceEqual(original))switchProfile(original);restored=read().SequenceEqual(original);}catch(Exception){}}
    if(!restored)throw new IOException("元のプロファイルへ戻せませんでした。本体でプロファイル "+(original[2]+1)+" を選び直してください。");
   }
   if(failure!=null)throw new IOException("元のプロファイルに戻しましたが、照明の再読み込みを確認できません。 "+failure.Message,failure);return true;
  }
  internal static void Tests(string dir){
   byte[] state={6,4,0,5};int sends=0;Func<byte[]> read=()=>(byte[])state.Clone();Action<byte[]> send=p=>{sends++;state=(byte[])p.Clone();};if(!Run(0,read,send)||sends!=2||state[2]!=0||state[3]!=5)throw new InvalidDataException("Profile reload failed");sends=0;if(Run(4,read,send)||sends!=0)throw new InvalidDataException("Inactive profile switched");state=new byte[]{6,4,0,1};if(Run(0,read,send)||sends!=0)throw new InvalidDataException("Single profile switched");
   state=new byte[]{6,4,0,5};sends=0;bool failed=false;Action<byte[]> failAfterSwitch=p=>{state=(byte[])p.Clone();if(++sends==1)throw new IOException("simulated USB error");};try{Run(0,read,failAfterSwitch);}catch(IOException){failed=true;}if(!failed||state[2]!=0||sends!=2)throw new InvalidDataException("Failed switch was not restored");
   state=new byte[]{6,4,0,5};sends=0;Action<byte[]> failFirstRestore=p=>{sends++;if(sends==2)throw new IOException("simulated restore failure");state=(byte[])p.Clone();};if(!Run(0,read,failFirstRestore)||state[2]!=0||sends!=3)throw new InvalidDataException("Restore retry failed");
   state=new byte[]{6,4,0,5};sends=0;Action<byte[]> cannotRestore=p=>{sends++;if(sends>1)throw new IOException("disconnected");state=(byte[])p.Clone();};failed=false;try{Run(0,read,cannotRestore);}catch(IOException ex){failed=ex.Message.Contains("選び直して");}if(!failed)throw new InvalidDataException("Restore failure hidden");
   JsonFiles.Write(Path.Combine(dir,"lighting-reload-tests.json"),new{Passed=true,HardwareIo=false,NormalProfileRestored=true,InactiveProfileNotSwitched=true,SingleProfileNotSwitched=true,SendFailureRestoresOriginal=true,RestoreRetryVerified=true,RestoreFailureReported=true});
  }
 }
}

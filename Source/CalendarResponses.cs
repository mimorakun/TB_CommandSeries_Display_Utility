using System;using System.IO;using System.Net;using System.Net.Sockets;using System.Text;using System.Linq;using System.Collections.Generic;using System.Threading;using System.Web.Script.Serialization;
namespace DeviceDesk {
 internal sealed class CalendarReadError:IOException {internal CalendarReadError(string safeMessage):base(safeMessage){}}
 internal static partial class CalendarConnections {
  internal static Dictionary<string,object> DecodeResponse(string body){try{var result=new JavaScriptSerializer{MaxJsonLength=2*1024*1024}.Deserialize<Dictionary<string,object>>(body);if(result==null)throw new ArgumentException();return result;}catch(ArgumentException){throw new CalendarReadError("カレンダーから受け取った情報の形式を読み取れませんでした。");}catch(InvalidOperationException){throw new CalendarReadError("カレンダーから受け取った情報の形式を読み取れませんでした。");}}
  static string Reason(string body){try{var root=DecodeResponse(body);object value;if(!root.TryGetValue("error",out value))return "";var error=value as Dictionary<string,object>;var reasons=new List<string>();if(error==null)reasons.Add(Convert.ToString(value));else{foreach(var name in new[]{"errors","details"}){object entries;if(!error.TryGetValue(name,out entries))continue;var rows=entries as System.Collections.IList;if(rows==null)continue;foreach(var row in rows){var item=row as Dictionary<string,object>;object reason;if(item!=null&&item.TryGetValue("reason",out reason))reasons.Add(Convert.ToString(reason));}}}return reasons.FirstOrDefault(r=>new[]{"accessNotConfigured","SERVICE_DISABLED","insufficientPermissions","ACCESS_TOKEN_SCOPE_INSUFFICIENT","invalid_grant","invalid_client","rateLimitExceeded","userRateLimitExceeded","quotaExceeded"}.Contains(r))??"";}catch{return "";}}
  internal static CalendarReadError ResponseError(int status,string body){string reason=Reason(body),message;
   if(reason=="accessNotConfigured"||reason=="SERVICE_DISABLED")message="Google Calendar APIが有効になっていません。認証に使用したGoogle Cloudプロジェクトで有効にしてください。";
   else if(reason=="insufficientPermissions"||reason=="ACCESS_TOKEN_SCOPE_INSUFFICIENT")message="カレンダーの読み取り権限が不足しています。カレンダーの再認証で読み取りを許可してください。";
   else if(status==401||reason=="invalid_grant")message="カレンダーの認証が期限切れ、または取り消されています。カレンダーを再認証してください。";
   else if(reason=="invalid_client")message="カレンダーのアプリ登録情報を確認してください。";
   else if(status==404)message="対象のカレンダーが見つかりません。カレンダーIDと、そのアカウントの閲覧権限を確認してください。";
   else if(status==429||new[]{"rateLimitExceeded","userRateLimitExceeded","quotaExceeded"}.Contains(reason))message="カレンダーAPIの利用制限に達しました。時間を置いてから更新してください。";
   else if(status==403)message="カレンダーAPIへのアクセスが拒否されました。APIの有効化、読み取り権限、組織の制限を確認してください。";
   else if(status==0)message="カレンダーへ接続できません。ネットワーク接続を確認してください。";
   else message="カレンダーAPIから予定を取得できませんでした。";
   // Never surface arbitrary provider messages, URLs, account IDs or request data.
   return new CalendarReadError(message+(status>0?" (HTTP "+status+")":""));
  }
  static Dictionary<string,object> FixtureResponse(int status,string body){var listener=new TcpListener(IPAddress.Loopback,0);listener.Start(1);int port=((IPEndPoint)listener.LocalEndpoint).Port;Exception serverError=null;var thread=new Thread(()=>{try{using(var client=listener.AcceptTcpClient())using(var stream=client.GetStream()){stream.ReadTimeout=5000;ReadHeader(stream);byte[] payload=Encoding.UTF8.GetBytes(body),head=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+(status==200?" OK":" Error")+"\r\nContent-Type: application/json\r\nContent-Length: "+payload.Length+"\r\nConnection: close\r\n\r\n");stream.Write(head,0,head.Length);stream.Write(payload,0,payload.Length);}}catch(Exception e){serverError=e;}});thread.IsBackground=true;thread.Start();try{return ParseResponse(Create("http://127.0.0.1:"+port+"/fixture"));}finally{listener.Stop();thread.Join(6000);if(serverError!=null)throw new IOException("Calendar HTTP fixture failed",serverError);}}
  internal static void ResponseTests(string directory){
   const string google="{\"items\":[{\"summary\":\"Example\",\"start\":{\"dateTime\":\"2026-11-24T10:00:00+09:00\"},\"end\":{\"dateTime\":\"2026-11-24T11:00:00+09:00\"}},{\"summary\":\"All day\",\"start\":{\"date\":\"2026-11-24\"},\"end\":{\"date\":\"2026-11-25\"}},{\"status\":\"cancelled\"}],\"nextPageToken\":\"fixture-page\"}";
   var response=FixtureResponse(200,google);if(!(response["items"] is System.Collections.ArrayList))throw new Exception("Actual HTTP serializer representation changed");var events=ParseEvents("google",response);if(events.Count!=2||events[0].Title!="Example"||!events[1].AllDay||events[0].Start!=DateTimeOffset.Parse("2026-11-24T10:00:00+09:00").ToString("o"))throw new Exception("Google HTTP event parsing failed");
   if(ParseEvents("google",FixtureResponse(200,"{\"items\":[]}")).Count!=0||ParseEvents("google",FixtureResponse(200,"{}")).Count!=0)throw new Exception("An empty calendar is not an error");
   var old=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(google);if(ParseEvents("google",old).Count!=2)throw new Exception("Object-array compatibility changed");
   const string outlook="{\"value\":[{\"subject\":\"Example\",\"start\":{\"dateTime\":\"2026-11-24T01:00:00\"},\"end\":{\"dateTime\":\"2026-11-24T02:00:00\"},\"isAllDay\":false},{\"isCancelled\":true}]}";
   if(ParseEvents("outlook",FixtureResponse(200,outlook)).Count!=1)throw new Exception("Outlook HTTP event parsing failed");
   bool rejected=false;try{ParseEvents("google",DecodeResponse("{\"items\":{}}"));}catch(CalendarReadError){rejected=true;}if(!rejected)throw new Exception("Malformed event container accepted");
   rejected=false;try{FixtureResponse(403,"{\"error\":{\"message\":\"PRIVATE-MESSAGE\",\"errors\":[{\"reason\":\"insufficientPermissions\"}]}}");}catch(CalendarReadError e){rejected=e.Message.Contains("HTTP 403")&&e.Message.Contains("読み取り権限")&&!e.Message.Contains("PRIVATE-MESSAGE");}if(!rejected)throw new Exception("Safe HTTP error classification failed");
   if(!ResponseError(403,"{\"error\":{\"details\":[{\"reason\":\"SERVICE_DISABLED\"}]}}").Message.Contains("Google Calendar API"))throw new Exception("API-disabled classification failed");
   JsonFiles.Write(Path.Combine(directory,"calendar-response-tests.json"),new{Passed=true,HardwareIo=false,ExternalRequests=0,RealLoopbackHttp=true,TypedArrayListRegression=true,ObjectArrayCompatibility=true,GoogleTimedAndAllDay=true,CancelledEventsSkipped=true,EmptyCalendarAccepted=true,OutlookArrayList=true,PaginationTokenPreserved=response.ContainsKey("nextPageToken"),SafeHttpErrors=true,PrivateMessagesNotDisclosed=true});
  }
 }
}

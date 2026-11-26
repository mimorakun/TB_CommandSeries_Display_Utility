using System;
using System.Linq;
namespace DeviceDesk {
 internal static class KeyboardLeds {
 internal static readonly int[] Positions={0,1,2,3,4,5,6,7,8,9,10,11,12,14,15,48,49,50,51,52,53,54,55,56,57,58,13,59,60,61,62,63,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,144,145,146,147,148,149,150,151,152,153,154,155,156,157,158,159,192,193,194,195,196,197,198,199,200,201,202,203,204,206,205,207,240,241,242,243,244,288,289,290,291,292,293,294,295,296,297,245,246,247,248,249,250};
 static readonly int[] KeyIds={1,2,3,4,5,6,7,8,9,10,11,12,13,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,45,46,47,48,49,50,51,52,53,54,55,56,57,58,67,68,69,70,71,72,73,74,75,76,77,78,79,80,86,87,88,89,90,91,92,93,94,95,96,97,98,99,100,106,107,108,109,111,112,114,115,116,117,118,119,120,121,124,125,126,127,128,129,130,131,132,133,134,135,136,137,138,139};
 static readonly string[] KeyLabels={"Esc","F1","F2","F3","F4","F5","F6","F7","F8","F9","F10","F11","F12","`","1","2","3","4","5","6","7","8","9","0","-","=","Backspace","LED 36","Tab","Q","W","E","R","T","Y","U","I","O","P","[","]","\\","CapsLock","A","S","D","F","G","H","J","K","L",";","'","Enter","LED 80","LED 86","LED 87","Z","X","C","V","B","N","M",",",".","/","RightShift","LED 99","LED 100","LeftCtrl","Win","LeftAlt","LED 109","LED 111","Space","LED 114","LED 115","LED 116","LED 117","LED 118","Left","Down","Right","LED 124","LED 125","LED 126","LED 127","LED 128","LED 129","LED 130","LED 131","LED 132","LED 133","prev-track","next-track","LED 136","profile-change","LED 138","LED 139"};
 static readonly string[] KeypadLabels={"F14","-","8","2","+ 上","Mode 3","小数点","Profile","Num Lock","9","4","Mode 1","Enter 下","3","F15","*","6","1","Mode 2","Mode 4","Enter 上","F13","/","7","5","+ 下","Space","0","Num Lock表示灯","Shift表示灯","Shift Mode","リストレスト 左","リストレスト 右"};
 internal static int[] Ids(string device){return device=="KB7"?KeyIds:Enumerable.Range(0,33).ToArray();}
 internal static string[] Labels(string device){return device=="KB7"?KeyLabels:KeypadLabels;}
 internal static int[] Colors(string device,byte[] raw){return device=="KB7"?Positions.Select(p=>raw[10+p]<<16|raw[26+p]<<8|raw[42+p]).ToArray():Enumerable.Range(0,33).Select(i=>raw[9+3*i]<<16|raw[10+3*i]<<8|raw[11+3*i]).ToArray();}
 }
}
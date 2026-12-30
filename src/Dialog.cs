using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit;

static class Dialog
{
    static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    public static bool Ask(Window? owner,string title,string message,string action,bool cancel=true)
    {
        var panel=new StackPanel{Margin=new Thickness(24)};
        var box=new Window{
            Title="Orbit Presence",Content=panel,Width=450,SizeToContent=SizeToContent.Height,
            FontFamily=new FontFamily("Segoe UI"),FontSize=14,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,
            Background=Paint("#101622"),Foreground=Paint("#F3F6FC"),ShowInTaskbar=owner==null
        };
        if(owner!=null){box.Owner=owner;box.Icon=owner.Icon;}
        panel.Children.Add(new TextBlock{Text=title,FontSize=21,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,LineHeight=21,
            Foreground=Paint("#C6D9F0"),Margin=new Thickness(0,12,0,22)});
        var buttons=new StackPanel{HorizontalAlignment=HorizontalAlignment.Right,Orientation=Orientation.Horizontal};
        panel.Children.Add(buttons);
        Button Add(string text,bool primary){
            var b=new Button{Content=text,Padding=new Thickness(14,7,14,7),
                FontWeight=FontWeights.SemiBold,Margin=new Thickness(10,0,0,0),
                Foreground=Paint(primary?"#0E2929":"#F3F6FC"),Background=Paint(primary?"#60E2C2":"#243049"),
                BorderThickness=new Thickness(0)};
            buttons.Children.Add(b);
            return b;
        }
        if(cancel)Add("Cancel",false).IsCancel=true;
        var ok=Add(action,true);
        ok.IsDefault=!cancel;
        ok.Click+=(_,_)=>box.DialogResult=true;
        return box.ShowDialog()==true;
    }
    public static void Error(Window? owner,Exception e)
    {
        string msg=e switch{
            JsonException=>"Orbit couldn’t read a settings file. Check settings.json and the Codex hooks.json file for invalid JSON.",
            UnauthorizedAccessException=>"Orbit could not access a required file. Check your Windows profile permissions.",
            FileNotFoundException or DirectoryNotFoundException=>"A required file or folder is missing. Check the installation folder and try again.",
            IOException when e.Message.StartsWith("Orbit couldn’t") || e.Message.StartsWith("Another app") || e.Message.StartsWith("The Windows profile")=>e.Message,
            IOException=>"Orbit couldn’t read or save a file. Close any app using the file, then try again.",
            System.ComponentModel.Win32Exception=>"Windows could not open the requested application or link.",
            _=>"Please try again. If the problem continues, restart Orbit."
        };
        Ask(owner,"Orbit couldn’t complete the action",msg,"OK",false);
    }
}

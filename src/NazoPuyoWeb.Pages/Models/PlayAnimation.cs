namespace NazoPuyoWeb.Pages.Models;

// Display-only mapping. Each wall divides a column into independent chambers;
// preserve bottom-to-top order. If two frames are not related by settling or
// permitted additions, do not invent a trajectory. Never alter either board.
public static class PlayAnimation
{
    public static int[][] Motion(int[] before,int[] after,bool allowAdded,int[]? spawn=null)
    {
        if(before.Length!=78||after.Length!=78)return [];
        var moves=new List<int[]>();
        for(int x=0;x<6;x++)
        {
            int lo=0;
            for(int hi=0;hi<=13;hi++)
            {
                if(hi<13)
                {
                    bool a=before[hi*6+x]==7,b=after[hi*6+x]==7;
                    if(a!=b)return [];
                    if(!a)continue;
                }
                var from=Enumerable.Range(lo,hi-lo).Where(y=>before[y*6+x]!=0).ToArray();
                var to=Enumerable.Range(lo,hi-lo).Where(y=>after[y*6+x]!=0).ToArray();
                if(from.Length>to.Length||(!allowAdded||hi!=13)&&from.Length!=to.Length)return [];
                for(int i=0;i<from.Length;i++)
                {
                    if(before[from[i]*6+x]!=after[to[i]*6+x])return [];
                    if(from[i]!=to[i])moves.Add([to[i]*6+x,from[i]]);
                }
                var entries=spawn is {Length:12}&&hi==13
                    ?Enumerable.Range(0,2).Where(y=>spawn[y*6+x]!=0).ToArray():[];
                bool matches=entries.Length>=to.Length-from.Length
                    &&Enumerable.Range(0,to.Length-from.Length).All(i=>spawn![entries[i]*6+x]==after[to[from.Length+i]*6+x]);
                for(int i=from.Length;i<to.Length;i++)
                    moves.Add([to[i]*6+x,13+(matches?entries[i-from.Length]:i-from.Length)]);
                lo=hi+1;
            }
        }
        return moves.ToArray();
    }
    public static int[] Spawn(int route,int[] op,int column,int direction)
    {
        var cells=new int[12];bool valid=true;
        void Put(int x,int y,int c)
        {
            if(c==0)return;
            if(x is <0 or >5||y is <0 or >1||c is <1 or >5){valid=false;return;}
            cells[y*6+x]=c;
        }
        void Stack(int x,int bottom,int top){Put(x,0,bottom);Put(x,1,top);}
        if(route is 0 or 3 or 4&&op.Length==3&&op[0]==0)
        {
            int a=op[1],b=op[2];
            switch(direction)
            {
                case 0:Stack(column,a,b);break;
                case 1:Put(column,0,a);Put(column+1,0,b);break;
                case 2:Stack(column,b,a);break;
                case 3:Put(column,0,a);Put(column-1,0,b);break;
                default:valid=false;break;
            }
        }
        else if(route is 1 or 5&&op.Length==5&&op[0]==0)
        {
            int a=op[1],b=op[2],c=op[3],d=op[4];
            if(a==b&&b==c&&c==d)
            {
                if(direction is <0 or >4)return cells;
                Stack(column,direction+1,direction+1);Stack(column+1,direction+1,direction+1);
            }
            else switch(direction)
            {
                case 0:Stack(column,a,b);Stack(column+1,c,d);break;
                case 1:Stack(column,c,a);Stack(column+1,d,b);break;
                case 2:Stack(column-1,d,c);Stack(column,b,a);break;
                case 3:Stack(column-1,b,d);Stack(column,a,c);break;
                default:valid=false;break;
            }
        }
        else if(route is 2 or 6&&op.Length==5&&op[0]==3&&direction is >=0 and <=3)
        {
            var (dx,dy)=new (int,int)[]{(0,-1),(1,0),(0,1),(-1,0)}[direction];
            var points=new (int X,int Y)[]{(dx,dy),(dx-dy,dy+dx),(0,0),(-dy,dx)};
            int bottom=Enumerable.Range(0,4).Where(i=>op[i+1]!=0).Select(i=>points[i].Y).DefaultIfEmpty().Max();
            for(int i=0;i<4;i++)Put(column+points[i].X,bottom-points[i].Y,op[i+1]);
        }
        return valid?cells:new int[12];
    }

    public static HashSet<int> GhostPositions(int route,int[] op,int column,int direction,int[] before,int[] entered)
    {
        var spawn=Spawn(route,op,column,direction);
        return Motion(before,entered,true,spawn).Where(m=>m[1]>=13).Select(m=>m[0]).ToHashSet();
    }

    public static int? GhostAxis(int route,int[] op,int column,int direction,int[] before,int[] entered)
    {
        var spawn=Spawn(route,op,column,direction);
        if(column is <0 or >5)return null;
        bool big=route is 1 or 5&&op.Length==5&&op.Skip(1).Distinct().Count()==1;
        int row=big?0:route is 1 or 2 or 5 or 6?direction is 1 or 2?1:0:direction==2?1:0;
        int color=spawn[row*6+column];
        if(color==0)return null;
        foreach(var m in Motion(before,entered,true,spawn))
            if(m[0]%6==column&&m[1]==13+row&&entered[m[0]]==color)return m[0];
        return null;
    }

}

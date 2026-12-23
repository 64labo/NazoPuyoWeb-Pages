namespace NazoPuyoWeb.Pages.Models;

// Display-only mapping. Each wall divides a column into independent chambers;
// preserve bottom-to-top order. If two frames are not related by settling or
// permitted additions, do not invent a trajectory. Never alter either board.
public static class PlayAnimation
{
    public static int[][] Motion(int[] before,int[] after,bool allowAdded)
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
                for(int i=from.Length;i<to.Length;i++)
                    moves.Add([to[i]*6+x,13+i-from.Length]);
                lo=hi+1;
            }
        }
        return moves.ToArray();
    }
}

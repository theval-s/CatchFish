Shader "CatchFish/Hub/Upgrade Ambience"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        [IntRange] _Effect ("Effect mode", Range(0,12)) = 0
        _Pixels ("Native pixel dimensions (x,y)", Vector) = (100,50,0,0)
        _Tint ("Primary color", Color) = (0.4,0.8,0.8,1)
        _Accent ("Accent color", Color) = (1,0.5,0.3,1)
        _Speed ("Animation speed", Range(0,3)) = 1
        _Opacity ("Opacity", Range(0,1)) = 1
        _Seed ("Variation", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            float _Effect, _Speed, _Opacity, _Seed;
            float4 _Pixels, _Tint, _Accent;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float box(float2 p,float4 r)
            {
                return step(r.x,p.x)*step(r.y,p.y)*(1-step(r.x+r.z,p.x))*(1-step(r.y+r.w,p.y));
            }
            void paint(inout float4 c,float3 rgb,float alpha)
            {
                float a=saturate(alpha);
                float total=a+c.a*(1-a);
                c.rgb=(rgb*a+c.rgb*c.a*(1-a))/max(total,0.0001);
                c.a=total;
            }

            void flyer(inout float4 c,float2 p,float2 dims,float time,float lane,float speed,float direction,float phase,float3 hue)
            {
                float x=floor(fmod(time*speed+phase,dims.x+18))-9;
                if(direction<0) x=dims.x-1-x;
                float2 q=p-float2(x,floor(dims.y*lane));
                q.x*=direction;
                paint(c,float3(0.13,0.13,0.23),box(q,float4(-2,-1,4,1)));
                paint(c,hue,box(q,float4(-4,0,9,2)));
                paint(c,float3(0.12,0.11,0.19),box(q,float4(-3,2,6,1)));
                paint(c,float3(1,0.88,0.58),box(q,float4(4,0,1,1)));
                paint(c,float3(1,0.24,0.42),box(q,float4(-4,1,1,1)));
                paint(c,_Tint.rgb,box(q,float4(-2,2,4,1))*.9);
            }

            float4 traffic(float2 p,float2 dims,float time)
            {
                float4 c=0;
                flyer(c,p,dims,time,.22,10,1,8+_Seed*7,_Tint.rgb*.55);
                flyer(c,p,dims,time,.68,6,-1,27+_Seed*9,_Accent.rgb*.57);
                return c;
            }

            float4 news(float2 p,float2 dim,float t)
            {
                float2 uv=(p+.5)/dim;
                float4 c=float4(.09,.17,.27,1);
                paint(c,float3(.14,.28,.44),step(.12,uv.y)*(1-step(.88,uv.y)));
                float anchor=box(uv,float4(.12,.22,.42,.49));
                paint(c,float3(.12,.17,.23),anchor);
                float2 face=uv-float2(.33,.39);
                paint(c,float3(.89,.64,.47),step(length(face*float2(1.7,1)),.16));
                paint(c,float3(.19,.17,.21),box(uv,float4(.22,.23,.22,.10)));
                paint(c,float3(.07,.12,.19),box(uv,float4(.16,.54,.35,.23)));
                paint(c,float3(.85,.89,.92),box(uv,float4(.29,.54,.08,.17)));
                // The anchor blinks and the newsroom graphics/ticker update.
                float blink=step(.16,frac(t*.38));
                paint(c,float3(.16,.12,.20),box(uv,float4(.27,.38,.04,.05))*blink);
                paint(c,float3(.16,.12,.20),box(uv,float4(.38,.38,.04,.05))*blink);
                float chart=step(.55,uv.x)*(1-step(.90,uv.x))*step(.27,uv.y)*(1-step(.69,uv.y));
                float bar=step(uv.y,.32+.33*hash(float2(floor(uv.x*13),floor(t*.8))));
                paint(c,_Tint.rgb,chart*bar*.83);
                paint(c,float3(.90,.23,.30),step(.78,uv.y));
                float ticker=step(.47,hash(float2(floor((p.x+floor(t*8))*.5),0)));
                paint(c,float3(.95,.90,.76),step(.83,uv.y)*(1-step(.94,uv.y))*ticker);
                paint(c,float3(.77,.86,.92),box(uv,float4(.04,.04,.18,.09)));
                c.rgb*=.89+.11*step(.5,frac(p.y*.5));
                return c;
            }

            float4 hologram(float2 p,float2 dim,float t)
            {
                float2 uv=(p+.5)/dim;
                float4 c=float4(_Tint.rgb*.15,.78);
                float grid=max(1-step(1,fmod(p.x,6)),1-step(1,fmod(p.y,5)));
                paint(c,_Tint.rgb,grid*.16);
                float signal=.5+.15*sin(uv.x*17+t*1.6)+.08*sin(uv.x*41-t*2.7);
                paint(c,_Tint.rgb,1-step(1.1/dim.y,abs(uv.y-signal)));
                float bar=step(uv.y,.2+.65*hash(float2(floor(uv.x*13),floor(t*.7))));
                paint(c,_Accent.rgb,bar*box(uv,float4(.70,.14,.23,.72))*.55);
                paint(c,_Tint.rgb,step(.6,hash(float2(floor(p.x/2),floor(p.y/2)+floor(t))))*box(uv,float4(.08,.10,.27,.12))*.65);
                float sweep=1-step(1.1/dim.y,abs(uv.y-frac(t*.24)));
                paint(c,_Tint.rgb,sweep*.44);
                return c;
            }

            float4 fire(float2 p,float2 dim,float t)
            {
                float2 uv=(p+.5)/dim;
                // Bottom pile of logs and embers; each flame tapers and dances independently.
                float4 c=0;
                float coal=box(uv,float4(.12,.83,.76,.14));
                paint(c,float3(.23,.095,.055),coal);
                float ember=step(.56,hash(float2(p.x,floor(t*9)+p.y)));
                paint(c,float3(.98,.33,.09),coal*ember*.92);
                for(int j=0;j<4;j++)
                {
                    float seed=j*3.17+_Seed;
                    float center=.22+j*.18+.058*sin(t*4.8+seed+uv.y*8);
                    float height=.43+.19*sin(t*5.2+seed)+.10*sin(t*10.4+seed);
                    float y=1-uv.y;
                    float width=.14*saturate(1-y/max(height,.1))+.025;
                    float shape=step(abs(uv.x-center),width)*step(y,height)*step(.05,y);
                    paint(c,float3(.98,.25,.055),shape*.95);
                    paint(c,float3(1,.64,.13),shape*step(abs(uv.x-center),width*.65)*step(y,height*.8));
                    paint(c,float3(1,.90,.47),shape*step(abs(uv.x-center),width*.36)*step(y,height*.45));
                }
                float spark=step(.986,hash(float2(p.x,floor(p.y+t*9))))*step(uv.y,.72)*step(.1,uv.y);
                paint(c,float3(1,.68,.26),spark*.78);
                return c;
            }

            float4 water(float2 p,float2 dim,float t)
            {
                float4 c=0;
                float row=floor(p.y);
                float w=sin(p.x*.46+row*2.2+t*1.8);
                float rip=step(.82,w)*step(.62,hash(float2(floor(p.x*.16),row)));
                paint(c,_Tint.rgb,rip*(.13+.14*sin(t+row)));
                float reflection=step(.92,sin(p.x*.34-row*.56-t*1.3))*step(.72,hash(float2(row,floor(p.x*.16))));
                paint(c,_Accent.rgb,reflection*.29);
                return c;
            }

            float4 floorRobot(float2 p,float2 dim,float t,bool serving)
            {
                float distance=dim.x-(serving?16:14);
                float travel=1-abs(frac(t*(serving?.085:.11))*2-1);
                float x=8+floor(max(distance,0)*travel);
                float2 q=p-float2(x,dim.y-5);
                float4 c=0;
                if(!serving)
                {
                    paint(c,float3(.17,.14,.17),box(q,float4(-6,-1,13,4)));
                    paint(c,float3(.32,.33,.37),box(q,float4(-5,-2,11,4)));
                    paint(c,float3(.75,.77,.71),box(q,float4(-4,-3,9,4)));
                    paint(c,float3(.45,.46,.49),box(q,float4(-3,-3,7,1)));
                    paint(c,_Tint.rgb,box(q,float4(3,-1,2,1)));
                }
                else
                {
                    float sway=floor(sin(t*4)*.7);
                    q.y+=sway;
                    paint(c,float3(.12,.12,.18),box(q,float4(-5,-7,11,8)));
                    paint(c,float3(.55,.53,.42),box(q,float4(-4,-8,9,8)));
                    paint(c,float3(.82,.72,.48),box(q,float4(-3,-9,7,1)));
                    paint(c,_Tint.rgb,box(q,float4(-3,-6,7,2)));
                    paint(c,float3(.24,.23,.29),box(q,float4(-4,0,3,2))+box(q,float4(2,0,3,2)));
                    paint(c,float3(.80,.65,.38),box(q,float4(-7,-12,15,2)));
                    paint(c,float3(.91,.83,.66),box(q,float4(-3,-15,3,3))+box(q,float4(1,-15,3,3)));
                }
                return c;
            }

            float4 ducks(float2 p,float2 dim,float t)
            {
                float4 c=0;
                for(int j=0;j<3;j++)
                {
                    float x=floor(fmod(t*2.1+j*8+_Seed,dim.x+18))-8;
                    float2 q=p-float2(x,floor(dim.y*(.35+j*.21)));
                    paint(c,float3(.19,.18,.20),box(q,float4(-2,0,5,2)));
                    paint(c,float3(.41,.34,.28),box(q,float4(-2,0,4,1)));
                    paint(c,float3(.29,.44,.30),box(q,float4(2,-1,2,2)));
                    paint(c,float3(.79,.52,.24),box(q,float4(4,0,1,1)));
                    paint(c,_Tint.rgb,box(q,float4(-4,2,7,1))*.23);
                }
                return c;
            }

            float4 steam(float2 p,float2 dim,float t)
            {
                float2 uv=(p+.5)/dim;
                float x=.5+.19*sin(uv.y*5+t*1.9)+.09*sin(uv.y*10-t*1.4);
                float a=(1-smoothstep(.03,.16,abs(uv.x-x)))*sin(uv.y*3.14159);
                a*=.23+.17*sin(t*1.7+uv.y*8);
                return float4(_Tint.rgb,a);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 dim=max(_Pixels.xy,1);
                float2 p=min(floor(float2(i.uv.x,1-i.uv.y)*dim),dim-1);
                float2 uv=(p+.5)/dim;
                float t=_Time.y*_Speed+_Seed*.31;
                float4 c=0;
                if(_Effect<.5) c=traffic(p,dim,t);
                else if(_Effect<1.5)
                {
                    float v=.56+.25*sin(t*1.4)+.17*sin(t*3.3);
                    c=float4(_Tint.rgb,saturate(v)*.75);
                }
                else if(_Effect<2.5) c=news(p,dim,t);
                else if(_Effect<3.5) c=hologram(p,dim,t);
                else if(_Effect<4.5) c=fire(p,dim,t);
                else if(_Effect<5.5) c=water(p,dim,t);
                else if(_Effect<6.5) c=floorRobot(p,dim,t,false);
                else if(_Effect<7.5) c=floorRobot(p,dim,t,true);
                else if(_Effect<8.5) c=ducks(p,dim,t);
                else if(_Effect<9.5) c=steam(p,dim,t);
                else if(_Effect<10.5)
                {
                    // Soft, subtle additive-looking glow over an existing neon strip.
                    float edge=saturate(1-length((uv-.5)*2));
                    float pulse=.68+.21*sin(t*2.3)+.11*sin(t*4.2);
                    c=float4(_Tint.rgb,edge*pulse*.38);
                }
                else if(_Effect<11.5)
                {
                    // Small flecks of foliage drift and glint within a tree canopy.
                    float2 q=p+float2(floor(sin(t*1.3+p.y*.26)*2),floor(t*.9));
                    float leaf=step(.91,hash(q))*step(.32,uv.y)*step(uv.y,.91);
                    c=float4(_Tint.rgb,leaf*.42);
                }
                else
                {
                    // The painted rooftop advertisement remains visible beneath a moving scan band.
                    float scan=1-step(1.6/dim.y,abs(uv.y-frac(t*.31)));
                    float pulse=.10+.06*sin(t*3.1);
                    c=float4(_Tint.rgb,pulse+scan*.38);
                }
                c.rgb*=i.color.rgb;
                c.a*=i.color.a*_Opacity;
                return c;
            }
            ENDCG
        }
    }
}

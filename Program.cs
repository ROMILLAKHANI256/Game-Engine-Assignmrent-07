// File: Program.cs
//
// Fix explained: some OpenTK versions expose
// Matrix4.CreateOrthographicOffCenter(float left, float right, float bottom, float top, float zNear, float zFar)
// but older/newer API names may differ (e.g., near, far). Using *named* args can break across versions.
// We switch to *positional* args to be version-agnostic: CreateOrthographicOffCenter(0, 800, 0, 600, -1, 1).

using OpenTK.Audio;
using OpenTK.Audio.OpenAL;
using OpenTK.Graphics.OpenGL4;                       // OpenGL API
using OpenTK.Mathematics;                            // Matrix4, Vector types
using OpenTK.Windowing.Common;                       // Frame events (OnLoad/OnUpdate/OnRender)
using OpenTK.Windowing.Desktop;                      // GameWindow/NativeWindowSettings
using OpenTK.Windowing.GraphicsLibraryFramework;     // Keyboard state
using SixLabors.ImageSharp.PixelFormats;             // Rgba32 pixel type
using System;
using System.IO;
using ImageSharp = SixLabors.ImageSharp.Image;       // Alias for brevity


namespace OpenTK_Sprite_Animation
{
    public class SpriteAnimationGame : GameWindow
    {
        private Character _character;                 // Handles animation state + UV selection
        private int _shaderProgram;                   // Linked GLSL program
        private int _vao, _vbo;                       // Geometry
        private int _texture; // Sprite sheet
        private float _posX = 400f, _posY = 300f; // world position
        private float _velocityY = 0f;
        private bool _isJumping = false;
        private const float Gravity = -900f;      // pixels/sec²
        private const float JumpForce = 450f;     // pixels/sec
        private const float GroundY = 300f;       // fixed floor height
        private Camera2D _camera;


        public SpriteAnimationGame()
            : base(
                new GameWindowSettings(),
                new NativeWindowSettings { Size = (800, 600), Title = "Sprite Animation" })
        { }

        protected override void OnLoad()
        {
            base.OnLoad();
            _camera = new Camera2D(800, 600);
            GL.ClearColor(0f, 0f, 0f, 0f);            // Transparent background (A=0)
            GL.Enable(EnableCap.Blend);               // Enable alpha blending
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            _shaderProgram = CreateShaderProgram();   // Compile + link
            _texture = LoadTexture("Sprite_Character.png"); // Upload sprite sheet

            // Quad vertices: [pos.x, pos.y, uv.x, uv.y], centered model space
            float w = 32f, h = 64f;                   // Half-size: results in 64x128 sprite
            float[] vertices =
            {
                -w, -h, 0f, 0f,
                 w, -h, 1f, 0f,
                 w,  h, 1f, 1f,
                -w,  h, 0f, 1f
            };

            _vao = GL.GenVertexArray();
            GL.BindVertexArray(_vao);

            _vbo = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

            // Attribute 0: vec2 position
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);

            // Attribute 1: vec2 texcoord
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));

            GL.UseProgram(_shaderProgram);

            // Bind sampler to texture unit 0 (WHY: avoid undefined default binding)
            int texLoc = GL.GetUniformLocation(_shaderProgram, "uTexture");
            GL.Uniform1(texLoc, 0);

            // Orthographic projection (pixel coordinates 0..800, 0..600)
            // IMPORTANT: positional args to avoid API-name mismatch across OpenTK versions.
            int projLoc = GL.GetUniformLocation(_shaderProgram, "projection");
            Matrix4 ortho = Matrix4.CreateOrthographicOffCenter(0, 800, 0, 600, -1, 1);
            GL.UniformMatrix4(projLoc, false, ref ortho);

            // Model transform: place the quad at window center (400,300)
            int modelLoc = GL.GetUniformLocation(_shaderProgram, "model");
            Matrix4 model = Matrix4.CreateTranslation(400, 300, 0);
            GL.UniformMatrix4(modelLoc, false, ref model);

            _character = new Character(_shaderProgram); // Initializes idle frame uniforms

            SoundManager.Init();
            SoundManager.PlayBackground();




        }

        protected override void OnUpdateFrame(FrameEventArgs e)
        {
            base.OnUpdateFrame(e);

            var keyboard = KeyboardState;
            Direction dir = Direction.None;
            bool running = false;

            if (keyboard.IsKeyDown(Keys.Right)) dir = Direction.Right;
            else if (keyboard.IsKeyDown(Keys.Left)) dir = Direction.Left;

            if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift))
                running = true;
                SoundManager.UpdateRun(running);
          
                

            // Jump start
            if (keyboard.IsKeyPressed(Keys.Space) && !_isJumping)
            {
                _velocityY = JumpForce;
                _isJumping = true;
                SoundManager.PlayJump();
            }

            // Apply gravity and position updates
            _velocityY += Gravity * (float)e.Time;
            _posY += _velocityY * (float)e.Time;

            // Ground collision
            if (_posY <= GroundY)
            {
                _posY = GroundY;
                _velocityY = 0f;
                _isJumping = false;
            }

            // Horizontal movement
            float baseSpeed = 200f;
            float speed = running ? baseSpeed * 1.8f : baseSpeed;
            if (dir == Direction.Right) _posX += speed * (float)e.Time;
            else if (dir == Direction.Left) _posX -= speed * (float)e.Time;

            // Update animation (added params)
            _camera.FollowSmooth(new Vector2(_posX, _posY), (float)e.Time);

            _character.Update((float)e.Time, dir, _isJumping, running);

            int projLoc = GL.GetUniformLocation(_shaderProgram, "projection");
            Matrix4 view = _camera.GetViewMatrix();
            GL.UniformMatrix4(projLoc, false, ref view);


            // Update model transform in shader (position)
            int modelLoc = GL.GetUniformLocation(_shaderProgram, "model");
            Matrix4 model = Matrix4.CreateTranslation(_posX, _posY, 0);
            GL.UniformMatrix4(modelLoc, false, ref model);

        }


        protected override void OnRenderFrame(FrameEventArgs e)
        {
            base.OnRenderFrame(e);

            GL.Clear(ClearBufferMask.ColorBufferBit);

            // Bind texture and VAO, then draw
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, _texture);
            GL.BindVertexArray(_vao);


            _character.Render();

            SwapBuffers();
        }

        protected override void OnUnload()
        {
            // Free GPU resources
            GL.DeleteProgram(_shaderProgram);
            GL.DeleteTexture(_texture);
            GL.DeleteBuffer(_vbo);
            GL.DeleteVertexArray(_vao);
            base.OnUnload();
        }

        // --- Shader creation utilities ---------------------------------------------------------

        private int CreateShaderProgram()
        {
            // Vertex Shader: transforms positions, flips V in UVs (image origin vs GL origin)
            string vs = @"
#version 330 core
layout(location = 0) in vec2 aPosition;
layout(location = 1) in vec2 aTexCoord;
out vec2 vTexCoord;
uniform mat4 projection;
uniform mat4 model;
void main() {
    gl_Position = projection * model * vec4(aPosition, 0.0, 1.0);
    vTexCoord = vec2(aTexCoord.x, 1.0 - aTexCoord.y); // flip V so PNGs read intuitively
}";

            // Fragment Shader: samples sub-rect of the sheet using uOffset/uSize
            string fs = @"
#version 330 core
in vec2 vTexCoord;
out vec4 color;
uniform sampler2D uTexture; // bound to texture unit 0
uniform vec2 uOffset;       // normalized UV start (0..1)
uniform vec2 uSize;         // normalized UV size  (0..1)
void main() {
    vec2 uv = uOffset + vTexCoord * uSize;
    color = texture(uTexture, uv);
}";

            int v = GL.CreateShader(ShaderType.VertexShader);
            GL.ShaderSource(v, vs);
            GL.CompileShader(v);
            CheckShaderCompile(v, "VERTEX");

            int f = GL.CreateShader(ShaderType.FragmentShader);
            GL.ShaderSource(f, fs);
            GL.CompileShader(f);
            CheckShaderCompile(f, "FRAGMENT");

            int p = GL.CreateProgram();
            GL.AttachShader(p, v);
            GL.AttachShader(p, f);
            GL.LinkProgram(p);
            CheckProgramLink(p);

            GL.DetachShader(p, v);
            GL.DetachShader(p, f);
            GL.DeleteShader(v);
            GL.DeleteShader(f);

            return p;
        }

        private static void CheckShaderCompile(int shader, string stage)
        {
            GL.GetShader(shader, ShaderParameter.CompileStatus, out int ok);
            if (ok == 0)
                throw new Exception($"{stage} SHADER COMPILE ERROR:\n{GL.GetShaderInfoLog(shader)}");
        }

        private static void CheckProgramLink(int program)
        {
            GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int ok);
            if (ok == 0)
                throw new Exception($"PROGRAM LINK ERROR:\n{GL.GetProgramInfoLog(program)}");
        }

        // --- Texture loading ------------------------------------------------------------------

        private int LoadTexture(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Texture not found: {path}", path);

            using var img = ImageSharp.Load<Rgba32>(path); // decode to RGBA8

            int tex = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, tex);

            // Copy raw pixels to managed buffer then upload
            var pixels = new byte[4 * img.Width * img.Height];
            img.CopyPixelDataTo(pixels);

            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
                          img.Width, img.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);

            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);

            // Nearest: prevents bleeding between adjacent frames on the atlas
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

            // Clamp: avoid wrap artifacts at frame borders
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

            return tex;
        }



       
    }

    // --- Direction input abstraction -----------------------------------------------------------
    public enum Direction { None, Right, Left }

    // --- Animator ------------------------------------------------------------------------------
    public enum CharacterState
    {
        Idle,
        Walk,
        Run,
        Jump,
        Climb
    }

    public class Character
    {
        private readonly int _shader;
        private float _timer;
        private int _frame;
        private Direction _currentDir;
        private CharacterState _state;
        private CharacterState _lastState;

        // Timing
        private const float FrameTime = 0.15f;
        private const int FrameCount = 4;

        // Sprite sheet layout
        private const float FrameW = 64f;
        private const float FrameH = 128f;
        private const float Gap = 60f;
        private const float TotalW = FrameW + Gap;
        private const float SheetW = 4 * TotalW - Gap;
        private const float SheetH = 256f;

        public Character(int shader)
        {
            _shader = shader;
            _currentDir = Direction.Right;
            _state = CharacterState.Idle;
            _lastState = CharacterState.Idle;
            SetFrame(0, 0); // initial frame
        }

        public void Update(float delta, Direction dir, bool jumping, bool running)
        {
            // Determine state
            if (jumping)
                _state = CharacterState.Jump;
            else if (dir != Direction.None)
                _state = running ? CharacterState.Run : CharacterState.Walk;
            else
                _state = CharacterState.Idle;

            // Update facing direction
            if (dir != Direction.None)
                _currentDir = dir;

            // Only advance frame if state is Walk or Run
            if (_state == CharacterState.Walk || _state == CharacterState.Run)
            {
                float speedMultiplier = _state == CharacterState.Run ? 0.7f : 1.0f;
                _timer += delta;
                if (_timer >= FrameTime * speedMultiplier)
                {
                    _timer = 0f;
                    _frame = (_frame + 1) % FrameCount;
                }
            }
            else
            {
                // If state changed, keep last frame for Jump or Idle
                if (_state != _lastState)
                    _timer = 0f; // reset timer to avoid frame jump
                                 // do not advance _frame, just keep last one
            }

            // Determine row based on direction and state
            int row = _currentDir == Direction.Left ? 1 : 0; // simple two-row sheet
            SetFrame(_frame, row);

            _lastState = _state; // remember last state
        }

        public void Render()
        {
            GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
        }

        private void SetFrame(int col, int row)
        {
            float x = (col * TotalW) / SheetW;
            float y = (row * FrameH) / SheetH;
            float w = FrameW / SheetW;
            float h = FrameH / SheetH;

            GL.UseProgram(_shader);
            int off = GL.GetUniformLocation(_shader, "uOffset");
            int sz = GL.GetUniformLocation(_shader, "uSize");
            GL.Uniform2(off, x, y);
            GL.Uniform2(sz, w, h);
        }
    }

    public class Camera2D
    {
        public Vector2 Position { get; private set; } = Vector2.Zero;
        public float Zoom { get; private set; } = 1f;
        public int ViewWidth { get; }
        public int ViewHeight { get; }

        public Camera2D(int viewWidth, int viewHeight)
        {
            ViewWidth = viewWidth;
            ViewHeight = viewHeight;
        }

        public void Follow(Vector2 targetPos)
        {
            Position = targetPos - new Vector2(ViewWidth / 2f, ViewHeight / 2f);
        }

        public void FollowSmooth(Vector2 targetPos, float delta, float speed = 5f)
        {
            Vector2 target = targetPos - new Vector2(ViewWidth / 2f, ViewHeight / 2f);
            Vector2 pos = Position;

            // Smooth horizontal
            pos.X = MathHelper.Lerp(pos.X, target.X, speed * delta);

            // Smooth vertical only if target is above current camera
            if (target.Y > pos.Y)
            {
                pos.Y = MathHelper.Lerp(pos.Y, target.Y, speed * delta);
            }
            else
            {
                // Snap down if target is below camera (landing)
                pos.Y = target.Y;
            }

            Position = pos;
        }



        public void Clamp(Vector2 worldMin, Vector2 worldMax)
        {
            float x = MathF.Max(worldMin.X, MathF.Min(Position.X, worldMax.X - ViewWidth));
            float y = MathF.Max(worldMin.Y, MathF.Min(Position.Y, worldMax.Y - ViewHeight));
            Position = new Vector2(x, y);
        }

        public Matrix4 GetViewMatrix()
        {
            return Matrix4.CreateOrthographicOffCenter(Position.X, Position.X + ViewWidth, Position.Y, Position.Y + ViewHeight, -1f, 1f);
        }

        public void SetZoom(float zoom)
        {
            Zoom = MathF.Max(0.1f, zoom);
        }
    }


    public static class SoundManager
    {
        private static ALDevice _device;
        private static ALContext _context;
        private static int bgBuffer, bgSource;
        private static int jumpBuffer, jumpSource;
        private static int runBuffer, runSource;

        public static void Init()
        {
            
            // --- Create Audio Device + Context ---
            _device = ALC.OpenDevice(null); // open default audio device
            if (_device == ALDevice.Null)
                throw new Exception("Failed to open OpenAL device.");

            _context = ALC.CreateContext(_device, (int[])null);
            if (_context == ALContext.Null)
                throw new Exception("Failed to create OpenAL context.");

            ALC.MakeContextCurrent(_context);
           

            // --- Load WAV files ---
            string bgPath = Path.GetFullPath("background.wav");
            string jumpPath = Path.GetFullPath("jump.wav");
            string runPath = Path.GetFullPath("running.wav");



            bgBuffer = LoadWav(bgPath);
            jumpBuffer = LoadWav(jumpPath);
            runBuffer = LoadWav(runPath);

            // --- Create sound sources ---
            bgSource = AL.GenSource();
            AL.Source(bgSource, ALSourcei.Buffer, bgBuffer);
            AL.Source(bgSource, ALSourceb.Looping, true);

            jumpSource = AL.GenSource();
            AL.Source(jumpSource, ALSourcei.Buffer, jumpBuffer);

            runSource= AL.GenSource();
            AL.Source(runSource, ALSourcei.Buffer, runBuffer);

        }

        private static int LoadWav(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("Sound file not found: " + path);

            int buffer = AL.GenBuffer();

            using (var fs = File.OpenRead(path))
            using (var reader = new BinaryReader(fs))
            {
                // --- Read WAV header (same as before) ---
                string signature = new string(reader.ReadChars(4));
                if (signature != "RIFF") throw new NotSupportedException("Not a valid WAV file.");
                reader.ReadInt32();
                string format = new string(reader.ReadChars(4));
                if (format != "WAVE") throw new NotSupportedException("Not a valid WAVE file.");

                string fmtSig = new string(reader.ReadChars(4));
                int fmtSize = reader.ReadInt32();
                short audioFormat = reader.ReadInt16();
                short numChannels = reader.ReadInt16();
                int sampleRate = reader.ReadInt32();
                reader.ReadInt32(); // byte rate
                reader.ReadInt16(); // block align
                short bitsPerSample = reader.ReadInt16();

                if (fmtSize > 16)
                    reader.ReadBytes(fmtSize - 16);

                string dataSig = new string(reader.ReadChars(4));
                while (dataSig != "data")
                {
                    int chunkSize = reader.ReadInt32();
                    reader.ReadBytes(chunkSize);
                    dataSig = new string(reader.ReadChars(4));
                }

                int dataSize = reader.ReadInt32();
                byte[] soundData = reader.ReadBytes(dataSize);

                ALFormat alFormat =
                    numChannels == 1 && bitsPerSample == 8 ? ALFormat.Mono8 :
                    numChannels == 1 && bitsPerSample == 16 ? ALFormat.Mono16 :
                    numChannels == 2 && bitsPerSample == 8 ? ALFormat.Stereo8 :
                    ALFormat.Stereo16;

                // --- FIX: Pin the array and pass pointer ---
                unsafe
                {
                    fixed (byte* ptr = soundData)
                    {
                        AL.BufferData(buffer, alFormat, (nint)ptr, soundData.Length, sampleRate);
                    }
                }
            }

            return buffer;
        }



        public static void PlayBackground()
        {
            AL.SourcePlay(bgSource);
            var state = (ALSourceState)AL.GetSource(bgSource, ALGetSourcei.SourceState);
           
        }

        public static void PlayJump()
        {
            
            AL.SourcePlay(jumpSource);
        }

        private static bool _runPlaying = false;

        

        public static void UpdateRun(bool running)
        {
            if (running && !_runPlaying)
            {
                AL.Source(runSource, ALSourceb.Looping, true);
                AL.SourcePlay(runSource);
                _runPlaying = true;
            }
            else if (!running && _runPlaying)
            {
                AL.SourceStop(runSource);
                _runPlaying = false;
            }
        }

        public static void StopBackground()
        {
            AL.SourceStop(bgSource);
        }

        public static void Cleanup()
        {
            

            AL.DeleteSource(bgSource);
            AL.DeleteSource(jumpSource);
            AL.DeleteBuffer(bgBuffer);
            AL.DeleteBuffer(jumpBuffer);

            ALC.MakeContextCurrent(ALContext.Null);
            if (_context != ALContext.Null)
            {
                ALC.DestroyContext(_context);
                _context = ALContext.Null;
            }
            if (_device != ALDevice.Null)
            {
                ALC.CloseDevice(_device);
                _device = ALDevice.Null;
            }

            
        }


    }






    // --- Entry point ---------------------------------------------------------------------------
    internal class Program
    {
        private static void Main()
        {
            using var game = new SpriteAnimationGame(); // Ensures Dispose/OnUnload is called
            game.Run();                                  // Game loop: Load -> (Update/Render)* -> Unload
        }
    }
}

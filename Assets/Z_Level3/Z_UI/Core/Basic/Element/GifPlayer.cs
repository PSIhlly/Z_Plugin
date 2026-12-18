using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Z_Texture;

namespace Z_Ui.Base
{
    [RequireComponent(typeof(Image))]
    public class GifPlayer : MonoBehaviour
    {
        private class CachedGif
        {
            public Sprite[] sprites;
            public float[] delays;
        }

        private static readonly Dictionary<int, CachedGif> _cache = new Dictionary<int, CachedGif>();

        [SerializeField]
        public TextAsset gifAsset;

        [SerializeField]
        public float speedMultiplier = 1f;

        [SerializeField]
        public bool useUnscaledTime = true;

        private Image _image;
        private CachedGif _gif;
        private Coroutine _playCoroutine;
        private int _frameIndex;

        private void Awake()
        {
            _image = GetComponent<Image>();
        }

        private void OnEnable()
        {
            if (_image == null)
                _image = GetComponent<Image>();
            EnsureLoaded();
            if (_gif != null && _gif.sprites.Length > 0 && _image != null)
            {
                _image.sprite = _gif.sprites[_frameIndex % _gif.sprites.Length];
                if (_gif.sprites.Length > 1 && _playCoroutine == null)
                    _playCoroutine = StartCoroutine(PlayLoop());
            }
        }

        private void OnDisable()
        {
            if (_playCoroutine != null)
            {
                StopCoroutine(_playCoroutine);
                _playCoroutine = null;
            }
        }

        public void SetGifAsset(TextAsset asset)
        {
            gifAsset = asset;
            _gif = null;
            _frameIndex = 0;
            if (_playCoroutine != null)
            {
                StopCoroutine(_playCoroutine);
                _playCoroutine = null;
            }
            if (isActiveAndEnabled)
            {
                OnEnable();
            }
        }

        private void EnsureLoaded()
        {
            if (_gif != null || gifAsset == null)
                return;

            int key = gifAsset.GetInstanceID();
            if (_cache.TryGetValue(key, out var cached))
            {
                _gif = cached;
                return;
            }

            byte[] bytes = gifAsset.bytes;
            if (bytes == null || bytes.Length == 0)
                return;

            var frames = TextureHelper.GetGifFramesByByte(bytes);
            if (frames == null || frames.Count == 0)
                return;

            var sprites = new Sprite[frames.Count];
            var delays = new float[frames.Count];
            for (int i = 0; i < frames.Count; i++)
            {
                var tex = frames[i].texture;
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    sprites[i] = TextureHelper.GetSpriteByTexture(tex);
                }
                delays[i] = Mathf.Max(0.02f, frames[i].delaySeconds);
            }

            _gif = new CachedGif { sprites = sprites, delays = delays };
            _cache[key] = _gif;
        }

        private IEnumerator PlayLoop()
        {
            while (_gif != null && _gif.sprites != null && _gif.sprites.Length > 1 && _image != null)
            {
                float speed = speedMultiplier > 0.01f ? speedMultiplier : 1f;
                float wait = Mathf.Max(0.02f, _gif.delays[_frameIndex] / speed);
                if (useUnscaledTime)
                    yield return new WaitForSecondsRealtime(wait);
                else
                    yield return new WaitForSeconds(wait);

                if (_gif == null || _gif.sprites == null || _gif.sprites.Length == 0 || _image == null)
                    break;

                _frameIndex = (_frameIndex + 1) % _gif.sprites.Length;
                _image.sprite = _gif.sprites[_frameIndex];
            }
            _playCoroutine = null;
        }
    }
}

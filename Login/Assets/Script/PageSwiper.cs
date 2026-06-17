using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;

public class PageSwiper : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("滑动动画时长")]
    public float scrollDuration = 0.3f;
    [Header("快速滑动判定阈值")]
    public float fastSwipeDistance = 100f;
    public float fastSwipeTime = 0.3f;

    private ScrollRect scrollRect;
    private RectTransform viewportRt;
    private RectTransform contentRt;
    private RectTransform[] pageRts;

    private Vector2 startDragPos;
    private float dragStartTime;
    private int currentPage = 0;
    private bool isScrolling = false;

    private float[] pageNormalizedPositions;
    private float singlePageWidth;

    void Start()
    {
        scrollRect = GetComponent<ScrollRect>();
        viewportRt = scrollRect.viewport;
        contentRt = scrollRect.content;

        pageRts = new RectTransform[contentRt.childCount];
        for (int i = 0; i < contentRt.childCount; i++)
        {
            pageRts[i] = contentRt.GetChild(i).GetComponent<RectTransform>();
        }

        // 延迟一帧再计算尺寸，防止UI未渲染尺寸读取错误
        StartCoroutine(DelayRefreshLayout());
    }

    void Update()
    {
        if (viewportRt == null) return;
        // 可视区域尺寸变化时刷新
        if (Mathf.Abs(singlePageWidth - viewportRt.rect.width) > 0.1f)
        {
            RefreshAllPageSizeAndPosition();
            // 刷新后跳转到当前页
            if (!isScrolling)
                StartCoroutine(SmoothScrollToPage(currentPage));
        }
    }

    IEnumerator DelayRefreshLayout()
    {
        yield return new WaitForEndOfFrame();
        RefreshAllPageSizeAndPosition();
        // 初始定位第一页
        StartCoroutine(SmoothScrollToPage(0));
    }

    void RefreshAllPageSizeAndPosition()
    {
        singlePageWidth = viewportRt.rect.width;
        int pageCount = pageRts.Length;

        // 给每一页设置宽度
        foreach (var page in pageRts)
        {
            page.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, singlePageWidth);
            // 无LayoutGroup时手动横向排列，有LayoutGroup可注释本行
            page.anchoredPosition = new Vector2(page.GetSiblingIndex() * singlePageWidth, 0);
        }

        pageNormalizedPositions = new float[pageCount];
        float contentTotalWidth = contentRt.rect.width;
        float scrollMaxRange = contentTotalWidth - singlePageWidth;

        // 修复分母<=0的边界情况：只有一页时禁止滚动
        if (scrollMaxRange <= 0)
        {
            scrollRect.enabled = false;
            pageNormalizedPositions[0] = 0;
            return;
        }
        scrollRect.enabled = true;

        // 计算每一页归一化坐标
        for (int i = 0; i < pageCount; i++)
        {
            float pixelOffset = i * singlePageWidth;
            pageNormalizedPositions[i] = pixelOffset / scrollMaxRange;
        }
    }

    #region 拖拽逻辑
    public void OnBeginDrag(PointerEventData eventData)
    {
        // 拖拽时直接终止正在执行的平滑滚动，防止冲突回弹
        StopAllCoroutines();
        isScrolling = false;
        startDragPos = eventData.position;
        dragStartTime = Time.time;
    }

    public void OnDrag(PointerEventData eventData)
    {
        // 原生Scroll自行处理拖拽
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (isScrolling) return;

        Vector2 dragOffset = eventData.position - startDragPos;
        float dragCostTime = Time.time - dragStartTime;

        // 快速滑动翻页
        if (Mathf.Abs(dragOffset.x) > fastSwipeDistance && dragCostTime < fastSwipeTime)
        {
            if (dragOffset.x > 0)
                GoPrevPage();
            else
                GoNextPage();
        }
        else
        {
            // 就近吸附
            float currentNorm = scrollRect.horizontalNormalizedPosition;
            int nearest = 0;
            float minDiff = float.MaxValue;
            for (int i = 0; i < pageNormalizedPositions.Length; i++)
            {
                float diff = Mathf.Abs(currentNorm - pageNormalizedPositions[i]);
                if (diff < minDiff)
                {
                    minDiff = diff;
                    nearest = i;
                }
            }
            StartCoroutine(SmoothScrollToPage(nearest));
        }
    }
    #endregion

    #region 页面跳转
    public void GoNextPage()
    {
        if (currentPage < pageRts.Length - 1)
        {
            currentPage++;
            StartCoroutine(SmoothScrollToPage(currentPage));
        }
    }

    public void GoPrevPage()
    {
        if (currentPage > 0)
        {
            currentPage--;
            StartCoroutine(SmoothScrollToPage(currentPage));
        }
    }

    IEnumerator SmoothScrollToPage(int targetPage)
    {
        isScrolling = true;
        currentPage = targetPage;

        float startNorm = scrollRect.horizontalNormalizedPosition;
        float targetNorm = pageNormalizedPositions[targetPage];
        float timer = 0;

        while (timer < scrollDuration)
        {
            float t = timer / scrollDuration;
            scrollRect.horizontalNormalizedPosition = Mathf.Lerp(startNorm, targetNorm, t);
            timer += Time.deltaTime;
            yield return null;
        }

        scrollRect.horizontalNormalizedPosition = targetNorm;
        isScrolling = false;
    }
    #endregion
}
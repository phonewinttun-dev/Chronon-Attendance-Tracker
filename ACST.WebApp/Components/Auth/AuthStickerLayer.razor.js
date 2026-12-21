// Interactive sticker stage: draggable, cursor parallax, and click 360-degree spin.
// Sticker artwork credit: Samiran De - Stick It Up (MIT License, https://stickitupx.vercel.app/)

export function initStickerStage(stageElement) {
    if (!stageElement) {
        return { dispose() {} };
    }

    const reducedMotionQuery = window.matchMedia('(prefers-reduced-motion: reduce)');
    const cleanups = [];
    let rafId = 0;
    let targetMx = 0;
    let targetMy = 0;

    const onWindowPointerMove = (event) => {
        if (reducedMotionQuery.matches || event.pointerType !== 'mouse') {
            return;
        }

        const halfWidth = window.innerWidth / 2 || 1;
        const halfHeight = window.innerHeight / 2 || 1;
        targetMx = Math.max(-1, Math.min(1, (event.clientX - halfWidth) / halfWidth));
        targetMy = Math.max(-1, Math.min(1, (event.clientY - halfHeight) / halfHeight));

        if (!rafId) {
            rafId = window.requestAnimationFrame(() => {
                stageElement.style.setProperty('--mx', targetMx.toFixed(3));
                stageElement.style.setProperty('--my', targetMy.toFixed(3));
                rafId = 0;
            });
        }
    };

    window.addEventListener('pointermove', onWindowPointerMove, { passive: true });
    cleanups.push(() => window.removeEventListener('pointermove', onWindowPointerMove));

    const stickers = stageElement.querySelectorAll('[data-sticker-draggable]');
    stickers.forEach((sticker) => {
        const baseRotate = Number(sticker.dataset.baseRotate || '0');
        let offsetX = 0;
        let offsetY = 0;
        let spinDegrees = 0;
        let activePointerId = null;
        let startClientX = 0;
        let startClientY = 0;
        let hasDragged = false;

        sticker.style.rotate = `${baseRotate}deg`;

        const triggerSpin = () => {
            if (reducedMotionQuery.matches) {
                return;
            }
            spinDegrees += 360;
            sticker.style.rotate = `${baseRotate + spinDegrees}deg`;
        };

        const onPointerDown = (event) => {
            if (event.button !== 0 && event.pointerType === 'mouse') {
                return;
            }
            activePointerId = event.pointerId;
            startClientX = event.clientX;
            startClientY = event.clientY;
            hasDragged = false;
            sticker.classList.add('is-dragging');
            try {
                sticker.setPointerCapture(event.pointerId);
            } catch {
                // Ignore if pointer capture is unsupported
            }
        };

        const onPointerMove = (event) => {
            if (activePointerId !== event.pointerId) {
                return;
            }
            const deltaX = event.clientX - startClientX;
            const deltaY = event.clientY - startClientY;
            if (!hasDragged && Math.hypot(deltaX, deltaY) > 5) {
                hasDragged = true;
            }
            if (hasDragged) {
                sticker.style.translate = `${offsetX + deltaX}px ${offsetY + deltaY}px`;
            }
        };

        const finishPointer = (event, cancelled) => {
            if (activePointerId !== event.pointerId) {
                return;
            }
            const deltaX = event.clientX - startClientX;
            const deltaY = event.clientY - startClientY;

            if (hasDragged && !cancelled) {
                offsetX += deltaX;
                offsetY += deltaY;
                sticker.style.translate = `${offsetX}px ${offsetY}px`;
            } else if (!hasDragged && !cancelled) {
                triggerSpin();
            }

            sticker.classList.remove('is-dragging');
            try {
                if (sticker.hasPointerCapture(event.pointerId)) {
                    sticker.releasePointerCapture(event.pointerId);
                }
            } catch {
                // Ignore release errors
            }
            activePointerId = null;
            hasDragged = false;
        };

        const onPointerUp = (event) => finishPointer(event, false);
        const onPointerCancel = (event) => finishPointer(event, true);
        const onKeyDown = (event) => {
            if (event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                triggerSpin();
            }
        };

        sticker.addEventListener('pointerdown', onPointerDown);
        sticker.addEventListener('pointermove', onPointerMove);
        sticker.addEventListener('pointerup', onPointerUp);
        sticker.addEventListener('pointercancel', onPointerCancel);
        sticker.addEventListener('keydown', onKeyDown);

        cleanups.push(() => {
            sticker.removeEventListener('pointerdown', onPointerDown);
            sticker.removeEventListener('pointermove', onPointerMove);
            sticker.removeEventListener('pointerup', onPointerUp);
            sticker.removeEventListener('pointercancel', onPointerCancel);
            sticker.removeEventListener('keydown', onKeyDown);
        });
    });

    return {
        dispose() {
            if (rafId) {
                window.cancelAnimationFrame(rafId);
                rafId = 0;
            }
            cleanups.forEach((cleanup) => cleanup());
        }
    };
}

import React, { useCallback, useEffect, useState } from "react";
import { Button, CircularProgress, Dialog } from "@mui/material";
import { Close } from "@mui/icons-material";

function Product3dModelModal(props) {
  const { isOpen, handleClose, modelSrc, modelAlt, closeLabel, loadingLabel, loadErrorText } = props;
  const [status, setStatus] = useState("loading");
  const [progress, setProgress] = useState(0);

  useEffect(() => {
    import('@google/model-viewer').catch(() => setStatus("error"));
  }, [])

  const viewerRef = useCallback((viewer) => {
    if (!viewer) {
      return;
    }

    const handleProgress = (event) => setProgress(event.detail.totalProgress);
    const handleLoad = () => setStatus("loaded");
    const handleError = () => setStatus("error");

    viewer.addEventListener("progress", handleProgress);
    viewer.addEventListener("load", handleLoad);
    viewer.addEventListener("error", handleError);

    return () => {
      viewer.removeEventListener("progress", handleProgress);
      viewer.removeEventListener("load", handleLoad);
      viewer.removeEventListener("error", handleError);
    };
  }, []);

  return (
    <Dialog
      open={isOpen}
      onClose={handleClose}
      slotProps={{
        paper: { className: "modal-3d-model" }
      }}
    >
      <div className="modal-3d-model__wrapper">
        {status !== "error" &&
          <model-viewer
            ref={viewerRef}
            src={modelSrc}
            alt={modelAlt}
            camera-controls
            loading="lazy"
            auto-rotate
            className="modal-3d-model__model-viewer"
          >
            <div slot="progress-bar"></div>
          </model-viewer>
        }
        {status === "loading" &&
          <div className="modal-3d-model__status" role="status">
            <CircularProgress
              variant={progress > 0 ? "determinate" : "indeterminate"}
              value={Math.round(progress * 100)}
            />
            <p className="modal-3d-model__status-text">{loadingLabel}</p>
          </div>
        }
        {status === "error" &&
          <div className="modal-3d-model__status" role="alert">
            <p className="modal-3d-model__status-text">{loadErrorText}</p>
          </div>
        }
      </div>
      <Button
        disableRipple
        onClick={handleClose}
        aria-label={closeLabel}
        className="modal-3d-model__close-button"
      >
        <Close />
      </Button>
    </Dialog>
  )
}

export default Product3dModelModal;

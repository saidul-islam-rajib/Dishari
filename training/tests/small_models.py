from pathlib import Path

import torch
from transformers import DFineConfig, DFineForObjectDetection, RfDetrConfig, RfDetrForObjectDetection

from training.infrastructure.settings import ModelSettings


def save_small_models(folder: Path) -> tuple[ModelSettings, ...]:
    torch.manual_seed(1)
    RfDetrForObjectDetection(_rf_detr()).save_pretrained(folder / "rf-detr")
    DFineForObjectDetection(_d_fine()).save_pretrained(folder / "d-fine")
    return (_settings("rf-detr", folder, 112), _settings("d-fine", folder, 128))


def _settings(name: str, folder: Path, side: int) -> ModelSettings:
    return ModelSettings(
        name=name,
        weights=str(folder / name),
        licence="Apache-2.0",
        source="https://example.org",
        side=side,
        mean=(0.5, 0.5, 0.5),
        deviation=(0.25, 0.25, 0.25),
    )


def _rf_detr() -> RfDetrConfig:
    backbone = RfDetrConfig().backbone_config.to_dict()
    backbone.pop("out_indices")
    backbone.pop("stage_names")
    backbone.update(
        hidden_size=48,
        num_attention_heads=2,
        num_hidden_layers=4,
        out_features=["stage1", "stage2", "stage3", "stage4"],
        image_size=112,
        num_windows=1,
        window_block_indexes=[],
    )
    return RfDetrConfig(
        backbone_config=backbone,
        d_model=64,
        decoder_ffn_dim=128,
        num_queries=20,
        group_detr=2,
        decoder_layers=2,
        decoder_self_attention_heads=4,
        decoder_cross_attention_heads=4,
    )


def _d_fine() -> DFineConfig:
    return DFineConfig(
        backbone_config={
            "model_type": "hgnet_v2",
            "hidden_sizes": [32, 64, 96, 128],
            "depths": [1, 1, 1, 1],
            "stem_channels": [3, 8, 16],
            "stage_in_channels": [16, 32, 64, 96],
            "stage_mid_channels": [8, 16, 24, 32],
            "stage_out_channels": [32, 64, 96, 128],
            "stage_num_blocks": [1, 1, 1, 1],
            "stage_numb_of_layers": [2, 2, 2, 2],
            "out_features": ["stage2", "stage3", "stage4"],
            "embedding_size": 16,
        },
        encoder_in_channels=[64, 96, 128],
        encoder_hidden_dim=64,
        encoder_ffn_dim=128,
        encoder_attention_heads=4,
        d_model=64,
        decoder_in_channels=[64, 64, 64],
        decoder_ffn_dim=128,
        decoder_layers=2,
        decoder_attention_heads=4,
        num_queries=30,
        num_denoising=10,
        freeze_backbone_batch_norms=False,
    )

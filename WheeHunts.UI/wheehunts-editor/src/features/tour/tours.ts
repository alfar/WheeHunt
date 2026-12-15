import type { MessageKey } from '../../i18n/I18n'
import type { Side } from './placement'
import type { TourId } from './tourStore'

export interface TourStep {
  /** The `data-tour` attribute of the element to point at. A step whose element is not on screen is skipped. */
  anchor: string
  title: MessageKey
  body: MessageKey
  prefer?: readonly Side[]
}

export interface TourDefinition {
  /** The line in the offer card. */
  offer: MessageKey
  steps: readonly TourStep[]
}

/**
 * The four tours. Hunts and blueprints share them: a step about something only one of them has (the Play button, the
 * lift form) is left out when its element is not there, so the texts are worded for both.
 */
export const tours: Record<TourId, TourDefinition> = {
  editor: {
    offer: 'tour.editor.offer',
    steps: [
      { anchor: 'editor-outline', title: 'tour.editor.outline.title', body: 'tour.editor.outline.body', prefer: ['right'] },
      { anchor: 'editor-map', title: 'tour.editor.map.title', body: 'tour.editor.map.body' },
      { anchor: 'editor-new-scene', title: 'tour.editor.newScene.title', body: 'tour.editor.newScene.body', prefer: ['bottom', 'left'] },
      { anchor: 'editor-connect', title: 'tour.editor.connect.title', body: 'tour.editor.connect.body', prefer: ['bottom', 'left'] },
      { anchor: 'editor-blueprints', title: 'tour.editor.blueprints.title', body: 'tour.editor.blueprints.body', prefer: ['bottom', 'left'] },
      { anchor: 'editor-check', title: 'tour.editor.check.title', body: 'tour.editor.check.body', prefer: ['bottom', 'left'] },
      { anchor: 'editor-play', title: 'tour.editor.play.title', body: 'tour.editor.play.body', prefer: ['bottom', 'left'] },
      { anchor: 'editor-share', title: 'tour.editor.share.title', body: 'tour.editor.share.body', prefer: ['bottom', 'left'] },
    ],
  },
  scene: {
    offer: 'tour.scene.offer',
    steps: [
      { anchor: 'scene-tree', title: 'tour.scene.tree.title', body: 'tour.scene.tree.body', prefer: ['right'] },
      { anchor: 'scene-add-block', title: 'tour.scene.addBlock.title', body: 'tour.scene.addBlock.body', prefer: ['right'] },
      { anchor: 'scene-preview', title: 'tour.scene.preview.title', body: 'tour.scene.preview.body' },
      { anchor: 'scene-panel', title: 'tour.scene.panel.title', body: 'tour.scene.panel.body', prefer: ['left'] },
      { anchor: 'scene-setup', title: 'tour.scene.setup.title', body: 'tour.scene.setup.body', prefer: ['right'] },
      { anchor: 'scene-merge', title: 'tour.scene.merge.title', body: 'tour.scene.merge.body', prefer: ['right'] },
    ],
  },
  play: {
    offer: 'tour.play.offer',
    steps: [
      { anchor: 'play-tabs', title: 'tour.play.tabs.title', body: 'tour.play.tabs.body', prefer: ['bottom'] },
      { anchor: 'play-start', title: 'tour.play.start.title', body: 'tour.play.start.body', prefer: ['bottom', 'right'] },
      { anchor: 'play-sessions', title: 'tour.play.sessions.title', body: 'tour.play.sessions.body', prefer: ['bottom', 'left'] },
    ],
  },
  share: {
    offer: 'tour.share.offer',
    steps: [
      { anchor: 'share-pick', title: 'tour.share.pick.title', body: 'tour.share.pick.body', prefer: ['bottom', 'right'] },
      { anchor: 'share-lift', title: 'tour.share.lift.title', body: 'tour.share.lift.body', prefer: ['top', 'bottom'] },
      { anchor: 'share-publish', title: 'tour.share.publish.title', body: 'tour.share.publish.body', prefer: ['bottom'] },
      { anchor: 'share-details', title: 'tour.share.details.title', body: 'tour.share.details.body', prefer: ['top', 'bottom'] },
    ],
  },

  // The panels on the right. Each is offered the first time that kind of panel opens, and the cards sit to the left of it.
  scenePanel: {
    offer: 'tour.scenePanel.offer',
    steps: [
      { anchor: 'panel-scene-form', title: 'tour.scenePanel.form.title', body: 'tour.scenePanel.form.body', prefer: ['left'] },
      { anchor: 'panel-scene-open', title: 'tour.scenePanel.open.title', body: 'tour.scenePanel.open.body', prefer: ['left'] },
      { anchor: 'panel-scene-start', title: 'tour.scenePanel.start.title', body: 'tour.scenePanel.start.body', prefer: ['left'] },
      { anchor: 'panel-scene-next', title: 'tour.scenePanel.next.title', body: 'tour.scenePanel.next.body', prefer: ['left'] },
      { anchor: 'panel-scene-delete', title: 'tour.scenePanel.delete.title', body: 'tour.scenePanel.delete.body', prefer: ['left'] },
    ],
  },
  connectionPanel: {
    offer: 'tour.connectionPanel.offer',
    steps: [
      { anchor: 'panel-conn-enforced', title: 'tour.connectionPanel.enforced.title', body: 'tour.connectionPanel.enforced.body', prefer: ['left'] },
      { anchor: 'panel-conn-unlock', title: 'tour.connectionPanel.unlock.title', body: 'tour.connectionPanel.unlock.body', prefer: ['left'] },
      { anchor: 'panel-conn-save', title: 'tour.connectionPanel.save.title', body: 'tour.connectionPanel.save.body', prefer: ['left'] },
    ],
  },
  rolePanel: {
    offer: 'tour.rolePanel.offer',
    steps: [
      { anchor: 'panel-role-name', title: 'tour.rolePanel.name.title', body: 'tour.rolePanel.name.body', prefer: ['left'] },
      { anchor: 'panel-role-start', title: 'tour.rolePanel.start.title', body: 'tour.rolePanel.start.body', prefer: ['left'] },
      { anchor: 'panel-role-attributes', title: 'tour.rolePanel.attributes.title', body: 'tour.rolePanel.attributes.body', prefer: ['left'] },
      { anchor: 'panel-role-save', title: 'tour.rolePanel.save.title', body: 'tour.rolePanel.save.body', prefer: ['left', 'bottom'] },
    ],
  },
  itemPanel: {
    offer: 'tour.itemPanel.offer',
    steps: [
      { anchor: 'panel-item-name', title: 'tour.itemPanel.name.title', body: 'tour.itemPanel.name.body', prefer: ['left'] },
      { anchor: 'panel-item-look', title: 'tour.itemPanel.look.title', body: 'tour.itemPanel.look.body', prefer: ['left'] },
      { anchor: 'panel-item-start', title: 'tour.itemPanel.start.title', body: 'tour.itemPanel.start.body', prefer: ['left'] },
      { anchor: 'panel-item-save', title: 'tour.itemPanel.save.title', body: 'tour.itemPanel.save.body', prefer: ['left', 'bottom'] },
    ],
  },
  rulesPanel: {
    offer: 'tour.rulesPanel.offer',
    steps: [
      { anchor: 'panel-rules-add', title: 'tour.rulesPanel.add.title', body: 'tour.rulesPanel.add.body', prefer: ['left', 'top'] },
      { anchor: 'panel-rules-rule', title: 'tour.rulesPanel.rule.title', body: 'tour.rulesPanel.rule.body', prefer: ['left'] },
      { anchor: 'panel-rules-mode', title: 'tour.rulesPanel.mode.title', body: 'tour.rulesPanel.mode.body', prefer: ['left', 'bottom'] },
    ],
  },
  blockPanel: {
    offer: 'tour.blockPanel.offer',
    steps: [
      { anchor: 'panel-block-header', title: 'tour.blockPanel.header.title', body: 'tour.blockPanel.header.body', prefer: ['left'] },
      { anchor: 'panel-block-fields', title: 'tour.blockPanel.fields.title', body: 'tour.blockPanel.fields.body', prefer: ['left'] },
      { anchor: 'panel-block-visible', title: 'tour.blockPanel.visible.title', body: 'tour.blockPanel.visible.body', prefer: ['left'] },
      { anchor: 'panel-block-areas', title: 'tour.blockPanel.areas.title', body: 'tour.blockPanel.areas.body', prefer: ['left'] },
    ],
  },
  setupPanel: {
    offer: 'tour.setupPanel.offer',
    steps: [
      { anchor: 'panel-setup-section', title: 'tour.setupPanel.section.title', body: 'tour.setupPanel.section.body', prefer: ['left'] },
      { anchor: 'panel-setup-fields', title: 'tour.setupPanel.fields.title', body: 'tour.setupPanel.fields.body', prefer: ['left'] },
      { anchor: 'panel-setup-delete', title: 'tour.setupPanel.delete.title', body: 'tour.setupPanel.delete.body', prefer: ['left', 'bottom'] },
    ],
  },
}
